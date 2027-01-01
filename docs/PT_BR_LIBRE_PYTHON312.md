# LibreTranslate: Python 3.12 no instalador

Base: `a5d7a06` (branch `3.0`).

Problema: com o Python Manager, o `python` comum baixa o runtime
mais novo (3.15). O `pip install libretranslate` nesse Python falha
ao gerar metadados do `numpy` (`metadata-generation-failed`), como na
foto do Alan (`pythoncore-3.15-64`).

Correção em `install-libretranslate.bat`:

- Procura Python compatível nesta ordem: `py -3.12`, `py -3.13`,
  `py -3.11`, `py -3.10`, `py -3.9`, `py -3.8`.
- Sem nenhum, pede ao Python Manager especificamente o 3.12:
  `py install 3.12` (reserva: `pymanager install 3.12`), e procura
  de novo com `py -3.12`.
- `python`/`python3` comum só é aceito se a versão estiver entre
  3.8 e 3.13; 3.14/3.15 é recusado.
- Sem Python Manager, baixa/instala o MSI oficial
  `python-manager-26.5.msi` como antes, mas depois pede
  `py install 3.12` — nunca roda o `python` comum, que baixaria o
  runtime mais novo.
- A checagem final também exige 3.8–3.13. O `pip install
  libretranslate` e o servidor rodam nesse Python, então uma
  instalação parcial feita no 3.15 é simplesmente ignorada.

Teste: publicar, compilar pelo Actions, baixar o pacote e dar dois
cliques no bat num PC só com Python 3.15: ele instala o 3.12,
instala o LibreTranslate nele e abre `http://localhost:5000`.
