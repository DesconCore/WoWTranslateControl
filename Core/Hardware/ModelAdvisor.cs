using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WoWTranslateControl.Core.Hardware;

public sealed record LlamaBuildInfo(string AssetName, string Url, string Label);

public sealed record ModelInfo(string FileName, string Url, long SizeBytes, string Label);

/// <summary>
/// 推荐引擎（需求 9）：
///   - GPU：NVIDIA 且显存足够 → CUDA 版 llama.cpp + 7B/3B 量化模型（模型全进显存）；
///   - 无 NVIDIA → CPU(AVX2) 版 + 小模型（1.5B/3B 按内存定）；
///   - llama.cpp 构建从 GitHub 最新 Release 实时取资产清单（版本号不硬编码，避免发布规律变化）；
///   - 模型清单固定指向 Hugging Face（国内可达，ADR-006 镜像优先）。
/// </summary>
public static class ModelAdvisor
{
    public sealed record Recommendation(string Summary, string LlamaAssetContains, string CpuAssetContains, ModelInfo Model);

    private const string HuggingFace = "https://huggingface.co";

    /// <summary>
    /// 模型清单（前两位 = 腾讯混元专用翻译模型 Hy-MT2，用户现役档，翻译质量优于通用 Qwen）。
    /// 大小来自 Hugging Face 仓库实测（2026-09-11）。
    /// </summary>
    public static readonly ModelInfo[] Models =
    {
        new("Hy-MT2-1.8B-Q4_K_M.gguf",
            $"{HuggingFace}/tencent/Hy-MT2-1.8B-GGUF/resolve/main/Hy-MT2-1.8B-Q4_K_M.gguf",
            1_133_080_448, "Hy-MT2 1.8B, modelo dedicado a tradução (~1,1GB, recomendado, melhor qualidade)"),
        new("Hy-MT2-7B-Q4_K_M.gguf",
            $"{HuggingFace}/tencent/Hy-MT2-7B-GGUF/resolve/main/Hy-MT2-7B-Q4_K_M.gguf",
            4_624_648_896, "Hy-MT2 7B, modelo dedicado a tradução (~4,6GB, qualidade máxima, GPU recomendada)"),
        new("Index-Translate-2B.Q4_K_M.gguf",
            $"{HuggingFace}/IndexTeam/Index-Translate-2B-GGUF/resolve/main/Index-Translate-2B.Q4_K_M.gguf",
            1_310_000_000, "Index-Translate 2B, dedicado a tradução (~1,2GB, arquitetura Qwen3.5 da Bilibili, 150 idiomas, mesma origem da API grátis oficial)"),
        new("Index-Translate-9B.Q4_K_M.gguf",
            $"{HuggingFace}/IndexTeam/Index-Translate-9B-GGUF/resolve/main/Index-Translate-9B.Q4_K_M.gguf",
            5_780_000_000, "Index-Translate 9B, dedicado a tradução (~5,4GB, arquitetura Qwen3.5 da Bilibili, GPU recomendada)"),
        new("qwen2.5-1.5b-instruct-q4_k_m.gguf",
            $"{HuggingFace}/Qwen/Qwen2.5-1.5B-Instruct-GGUF/resolve/main/qwen2.5-1.5b-instruct-q4_k_m.gguf",
            1_100_000_000, "Qwen2.5 1.5B geral (~1,1GB, alternativa mais leve/rápida pra FPS, qualidade um pouco menor)"),
        new("qwen2.5-3b-instruct-q4_k_m.gguf",
            $"{HuggingFace}/Qwen/Qwen2.5-3B-Instruct-GGUF/resolve/main/qwen2.5-3b-instruct-q4_k_m.gguf",
            2_200_000_000, "Qwen2.5 3B geral (~2,2GB, alternativa)"),
        new("qwen2.5-7b-instruct-q4_k_m.gguf",
            $"{HuggingFace}/Qwen/Qwen2.5-7B-Instruct-GGUF/resolve/main/qwen2.5-7b-instruct-q4_k_m.gguf",
            4_700_000_000, "Qwen2.5 7B geral (~4,7GB, alternativa)"),
    };

    public static Recommendation Recommend(GpuInfo gpu, int ramGb)
    {
        // 翻译专用模型（Hy-MT2）在所有档位都优先于通用模型：更小、翻译质量更高
        if (gpu.IsNvidia && gpu.VramMb >= 6000)
            return new Recommendation(
                $"NVIDIA {gpu.Name} detectada ({gpu.VramMb}MB de VRAM) — recomendado: llama.cpp CUDA + modelo Hy-MT2 7B todo na VRAM",
                "bin-win-cuda", "cudart",
                Models[1]);
        if (gpu.IsNvidia && gpu.VramMb >= 3000)
            return new Recommendation(
                $"NVIDIA {gpu.Name} detectada ({gpu.VramMb}MB de VRAM) — recomendado: llama.cpp CUDA + modelo Hy-MT2 1.8B (se o FPS engasgar em cidade/raid, baixe -ngl pra 16–24 ou use o Qwen2.5 1.5B)",
                "bin-win-cuda", "cudart",
                Models[0]);
        return new Recommendation(
            $"Nenhuma GPU NVIDIA utilizável detectada ({gpu.Name}), {ramGb}GB de RAM — recomendado: llama.cpp CPU + modelo Hy-MT2 1.8B (threads -t em 70% dos núcleos físicos)",
            "bin-win-cpu", "bin-win-cpu",
            Models[0]);
    }

    /// <summary>从 GitHub Release 列表 JSON 拉取：遍历最近 30 个 release，取第一个带 Windows zip 的
    /// （latest tag 可能只是空壳发布，实测 v0.4.0 无任何资产——不能只看 latest）。解析抽成纯函数便于单测。</summary>
    public static async Task<(List<LlamaBuildInfo> Builds, string Error)> FetchLlamaBuilds(CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get,
                "https://api.github.com/repos/ggml-org/llama.cpp/releases?per_page=30");
            req.Headers.UserAgent.ParseAdd("WoWTranslateControl/2.0");
            using var resp = await ProxyServer.SharedHttp.Client.SendAsync(req, ct).ConfigureAwait(false);
            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return (ExtractBuilds(json), "");
        }
        catch (Exception ex)
        {
            return (new List<LlamaBuildInfo>(),
                $"Não foi possível acessar a API do GitHub ({ex.Message}). Baixe manualmente o zip da versão mais recente em https://github.com/ggml-org/llama.cpp/releases e extraia na pasta llama.");
        }
    }

    /// <summary>解析 releases 列表 JSON，取第一个含 Windows zip 的 release。纯函数，可单测。</summary>
    public static List<LlamaBuildInfo> ExtractBuilds(string releasesJson)
    {
        using var doc = JsonDocument.Parse(releasesJson);
        foreach (var rel in doc.RootElement.EnumerateArray())
        {
            if (rel.ValueKind != JsonValueKind.Object ||
                !rel.TryGetProperty("assets", out var assets) ||
                assets.ValueKind != JsonValueKind.Array)
                continue;

            var builds = new List<LlamaBuildInfo>();
            foreach (var a in assets.EnumerateArray())
            {
                var name = a.GetProperty("name").GetString() ?? "";
                var url = a.GetProperty("browser_download_url").GetString() ?? "";
                if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                if (!name.Contains("win", StringComparison.OrdinalIgnoreCase)) continue; // 排除 linux/macos
                var label = name.Contains("cuda", StringComparison.OrdinalIgnoreCase) ? "CUDA (aceleração GPU NVIDIA)"
                    : name.Contains("vulkan", StringComparison.OrdinalIgnoreCase) ? "Vulkan"
                    : name.Contains("cpu", StringComparison.OrdinalIgnoreCase) ? "CPU (AVX2 geral)"
                    : null;
                if (label == null) continue;
                if (name.Contains("cudart", StringComparison.OrdinalIgnoreCase))
                    label = "Runtime CUDA (cudart, obrigatório na versão CUDA)";
                builds.Add(new LlamaBuildInfo(name, url, label));
            }
            if (builds.Count > 0) return builds;
        }
        return new List<LlamaBuildInfo>();
    }

    /// <summary>按推荐序排列构建清单：推荐的放最前；同优先级 x64 优先于 arm64；cudart 运行库殿后。</summary>
    public static List<LlamaBuildInfo> OrderBuilds(IEnumerable<LlamaBuildInfo> builds, Recommendation rec)
    {
        return builds
            .OrderByDescending(b => b.Url.Contains(rec.LlamaAssetContains, StringComparison.OrdinalIgnoreCase) &&
                                    !b.AssetName.Contains("cudart", StringComparison.OrdinalIgnoreCase))
            .ThenBy(b => b.AssetName.Contains("arm64", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(b => b.AssetName.Contains("cudart", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(b => b.AssetName, StringComparer.Ordinal)
            .ToList();
    }
}
