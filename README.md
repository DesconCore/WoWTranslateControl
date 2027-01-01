# WoWTranslateControl

[![US flag](https://flagcdn.com/20x15/us.png) English (US)](#en-us) · [![GB flag](https://flagcdn.com/20x15/gb.png) English (UK)](#en-gb) · [![DE flag](https://flagcdn.com/20x15/de.png) Deutsch](#de-de) · [![ES flag](https://flagcdn.com/20x15/es.png) Español (España)](#es-es) · [![MX flag](https://flagcdn.com/20x15/mx.png) Español (México)](#es-mx) · [![FR flag](https://flagcdn.com/20x15/fr.png) Français](#fr-fr) · [![IT flag](https://flagcdn.com/20x15/it.png) Italiano](#it-it) · [![KR flag](https://flagcdn.com/20x15/kr.png) 한국어](#ko-kr) · [![BR flag](https://flagcdn.com/20x15/br.png) Português (Brasil)](#pt-br) · [![RU flag](https://flagcdn.com/20x15/ru.png) Русский](#ru-ru) · [![CN flag](https://flagcdn.com/20x15/cn.png) 简体中文](#zh-cn) · [![TW flag](https://flagcdn.com/20x15/tw.png) 繁體中文](#zh-tw) · [![TR flag](https://flagcdn.com/20x15/tr.png) Türkçe](#tr-tr)

<a id="en-us"></a>

<details open>
<summary><h2><img src="https://flagcdn.com/24x18/us.png" alt="US flag" width="24" height="18"> English (US)</h2></summary>

Real-time chat translator for WoW 3.3.5: the server language is
English (US) only; server chat appears in your language and what
you type goes out in English. Your language defaults to
Portuguese (Brazil).

No AI: no local model and no OpenAI. Three translation services,
each one a fallback for the other:

- **MyMemory** — free, no key and no card (5,000 characters/day;
  50,000/day with a contact email). Active out of the box.
- **DeepL** — official API with your own key (create one at deepl.com/pro-api).
- **LibreTranslate** — runs on your own PC (self-hosted, free, no
  character limit; default `http://localhost:5000`, URL and optional
  key in Manage services). Fallback for the others.

### Supported languages

**Server language:** English (US) only.

**My language:** the 12 languages (locales) the WoW 3.3.5 client
accepts, plus Turkish:

| Language | Game locale |
| --- | --- |
| ![US flag](https://flagcdn.com/20x15/us.png) English (US) | enUS |
| ![GB flag](https://flagcdn.com/20x15/gb.png) English (United Kingdom) | enGB |
| ![DE flag](https://flagcdn.com/20x15/de.png) German | deDE |
| ![ES flag](https://flagcdn.com/20x15/es.png) Spanish (Spain) | esES |
| ![MX flag](https://flagcdn.com/20x15/mx.png) Spanish (Mexico) | esMX |
| ![FR flag](https://flagcdn.com/20x15/fr.png) French | frFR |
| ![IT flag](https://flagcdn.com/20x15/it.png) Italian | itIT |
| ![KR flag](https://flagcdn.com/20x15/kr.png) Korean | koKR |
| ![BR flag](https://flagcdn.com/20x15/br.png) Portuguese (Brazil) | ptBR |
| ![RU flag](https://flagcdn.com/20x15/ru.png) Russian | ruRU |
| ![CN flag](https://flagcdn.com/20x15/cn.png) Chinese Simplified | zhCN |
| ![TW flag](https://flagcdn.com/20x15/tw.png) Chinese Traditional | zhTW |
| ![TR flag](https://flagcdn.com/20x15/tr.png) Turkish | — (extra) |

### Installation tutorial (step by step)

1. **Download:** open the [latest Release](https://github.com/DesconCore/WoWTranslateControl/releases/latest)
   and download `WoWTranslateControl-vX.Y.Z.zip` (public download, no
   GitHub login needed).
2. **Extract** the ZIP into its own folder (for example
   `C:\WoWTranslateControl`), **not** inside the game folder. When
   updating later, extract the new ZIP over the same folder and keep
   your `settings.json` — your settings, DeepL key and MyMemory email
   live in it.
3. **Close WoW completely**, then open `WoWTranslateControl.exe`. If
   Windows SmartScreen asks, choose **More info → Run anyway** only
   when the ZIP came from the Release page above.
4. **Pick your language:** on the main screen choose **My language**
   (default Portuguese (Brazil)). **Server language** is English (US)
   only. The program interface itself can be Portuguese or English.
5. **Pick a translation service:** **MyMemory** is already active and
   free, with no key and no card (5,000 characters/day; 50,000/day
   after adding a contact email in **Manage services**). Optional:
   **DeepL** with your own API key, or **LibreTranslate** running on
   your PC (step 8). The others act as fallback if one fails.
6. **Point it at the game:** in **Game folder and deployment**, select
   your WoW 3.3.5 folder (the one containing `Wow.exe`). The
   translation DLL is deployed automatically, with a backup in
   `wtc_backup`.
7. **Play:** open WoW and log in. Incoming English chat appears in
   your language (prefix such as `[PT]`); what you type in your
   language goes out in English (prefix `[EN]`). If the game was
   already open, close and reopen it so the new DLL loads, and use
   `/reload` after changing language or channel settings. Check the
   **Is it working?** panel and **Test translation now** if anything
   looks wrong.
8. **Optional — LibreTranslate (free, no limit, on your PC):**
   double-click `install-libretranslate.bat`, next to the `.exe`. The
   first time it installs Python 3.12 and LibreTranslate by itself
   and can take a few minutes; after that it just opens the server.
   **Leave the black window open while you play** — closing it turns
   LibreTranslate off. Then, in **Manage services**, add/test
   LibreTranslate (`http://localhost:5000`) and select it.
9. **Update / remove:** to update, close WoW and the program, extract
   the new Release over the folder keeping `settings.json`, reopen.
   To remove, use **Uninstall Direct DLL** in the console (restores
   the original game files), then delete the program folder.

Full tutorial in Portuguese: [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### How to change the language

1. Open the program and, on the main screen, choose **My language**
   (yours). **Server language** stays English (US) only.
2. In game, type `/reload` for the change to take effect.
3. Done: incoming chat is translated into your language (with the
   language prefix, such as `[PT]`) and what you type goes out in
   English.

### Tutorial

Step by step in [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### How it works

- WPF console with a local filter/cache/glossary proxy on port 8080.
- The game folder gets `dinput8.dll` (proxy) and
  `WoWTranslateDirect.dll` (engine), which capture and rewrite chat
  inside the client.
- Chat text goes to DeepL/MyMemory over the internet.

### Warnings

- This is injection/hooking into the client: test it on your own
  server, with a copy of the client. Third-party servers may punish
  its use.
- The original project has no license; this fork is a personal
  adaptation.

</details>

<a id="en-gb"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/gb.png" alt="GB flag" width="24" height="18"> English (UK)</h2></summary>

Real-time chat translator for WoW 3.3.5: the server language is
English (US) only; server chat appears in your language and what
you type goes out in English. Your language defaults to
Portuguese (Brazil).

No AI: no local model and no OpenAI. Three translation services,
each one a fallback for the other:

- **MyMemory** — free, no key and no card (5,000 characters/day;
  50,000/day with a contact email). Active out of the box.
- **DeepL** — official API with your own key (create one at deepl.com/pro-api).
- **LibreTranslate** — runs on your own PC (self-hosted, free, no
  character limit; default `http://localhost:5000`, URL and optional
  key in Manage services). Fallback for the others.

### Supported languages

**Server language:** English (US) only.

**My language:** the 12 languages (locales) the WoW 3.3.5 client
accepts, plus Turkish: ![US flag](https://flagcdn.com/20x15/us.png) English (US) `enUS`, ![GB flag](https://flagcdn.com/20x15/gb.png) English (UK)
`enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) German `deDE`, ![ES flag](https://flagcdn.com/20x15/es.png) Spanish (Spain) `esES`,
![MX flag](https://flagcdn.com/20x15/mx.png) Spanish (Mexico) `esMX`, ![FR flag](https://flagcdn.com/20x15/fr.png) French `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) Italian `itIT`,
![KR flag](https://flagcdn.com/20x15/kr.png) Korean `koKR`, ![BR flag](https://flagcdn.com/20x15/br.png) Portuguese (Brazil) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) Russian
`ruRU`, ![CN flag](https://flagcdn.com/20x15/cn.png) Chinese Simplified `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) Chinese Traditional
`zhTW` and ![TR flag](https://flagcdn.com/20x15/tr.png) Turkish (extra).

### How to change the language

1. Open the programme and, on the main screen, choose **My language**
   (yours). **Server language** stays English (US) only.
2. In game, type `/reload` for the change to take effect.
3. Done: incoming chat is translated into your language (with the
   language prefix, such as `[PT]`) and what you type goes out in
   English.

### Tutorial

Step by step in [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### How it works

- WPF console with a local filter/cache/glossary proxy on port 8080.
- The game folder gets `dinput8.dll` (proxy) and
  `WoWTranslateDirect.dll` (engine), which capture and rewrite chat
  inside the client.
- Chat text goes to DeepL/MyMemory over the internet.

### Warnings

- This is injection/hooking into the client: test it on your own
  server, with a copy of the client. Third-party servers may punish
  its use.
- The original project has no licence; this fork is a personal
  adaptation.

</details>

<a id="de-de"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/de.png" alt="DE flag" width="24" height="18"> Deutsch</h2></summary>

Echtzeit-Chat-Übersetzer für WoW 3.3.5: Die Serversprache ist nur
Englisch (US); der Serverchat erscheint in deiner Sprache und was
du tippst, geht auf Englisch raus. Deine Sprache ist standardmäßig
Portugiesisch (Brasilien).

Keine KI: kein lokales Modell und kein OpenAI. Nur zwei
Übersetzungsdienste, jeder als Ersatz für den anderen:

- **MyMemory** — kostenlos, ohne Schlüssel und ohne Karte
  (5.000 Zeichen/Tag; 50.000/Tag mit Kontakt-E-Mail). Sofort aktiv.
- **DeepL** — offizielle API mit eigenem Schlüssel (erstellbar auf deepl.com/pro-api).
- **LibreTranslate** — läuft auf dem eigenen PC (selbst gehostet,
  kostenlos, ohne Zeichenlimit; Standard `http://localhost:5000`,
  URL und optionaler Schlüssel in den Diensten). Ersatz für die anderen.

### Unterstützte Sprachen

**Serversprache:** nur Englisch (US).

**Meine Sprache:** die 12 Sprachen (Locales), die der WoW-3.3.5-Client
akzeptiert, plus Türkisch: ![US flag](https://flagcdn.com/20x15/us.png) Englisch (US) `enUS`,
![GB flag](https://flagcdn.com/20x15/gb.png) Englisch (Großbritannien) `enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) Deutsch `deDE`,
![ES flag](https://flagcdn.com/20x15/es.png) Spanisch (Spanien) `esES`, ![MX flag](https://flagcdn.com/20x15/mx.png) Spanisch (Mexiko) `esMX`,
![FR flag](https://flagcdn.com/20x15/fr.png) Französisch `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) Italienisch `itIT`, ![KR flag](https://flagcdn.com/20x15/kr.png) Koreanisch
`koKR`, ![BR flag](https://flagcdn.com/20x15/br.png) Portugiesisch (Brasilien) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) Russisch `ruRU`,
![CN flag](https://flagcdn.com/20x15/cn.png) Chinesisch vereinfacht `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) Chinesisch traditionell
`zhTW` und ![TR flag](https://flagcdn.com/20x15/tr.png) Türkisch (extra).

### Sprache ändern

1. Öffne das Programm und wähle auf dem Hauptbildschirm
   **Meine Sprache** (deine). **Serversprache** bleibt nur Englisch (US).
2. Tippe im Spiel `/reload`, damit die Änderung wirksam wird.
3. Fertig: eingehender Chat wird in deine Sprache übersetzt (mit
   Sprachpräfix, z. B. `[PT]`) und was du tippst, geht auf Englisch raus.

### Anleitung

Schritt für Schritt in [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### So funktioniert es

- WPF-Konsole mit lokalem Filter-/Cache-/Glossar-Proxy auf Port 8080.
- Der Spielordner erhält `dinput8.dll` (Proxy) und
  `WoWTranslateDirect.dll` (Engine), die den Chat im Client
  erfassen und umschreiben.
- Der Chattext geht über das Internet an DeepL/MyMemory.

### Warnungen

- Das ist Injection/Hooking in den Client: Teste es auf deinem
  eigenen Server, mit einer Kopie des Clients. Server Dritter
  können die Nutzung bestrafen.
- Das Originalprojekt hat keine Lizenz; dieser Fork ist eine
  persönliche Anpassung.

</details>

<a id="es-es"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/es.png" alt="ES flag" width="24" height="18"> Español (España)</h2></summary>

Traductor de chat en tiempo real para WoW 3.3.5: el idioma del
servidor es solo inglés (EE. UU.); el chat del servidor aparece en
tu idioma y lo que escribes sale en inglés. Tu idioma por defecto
es portugués (Brasil).

Sin IA: sin modelo local y sin OpenAI. Solo dos servicios de
traducción, cada uno como reserva del otro:

- **MyMemory** — gratis, sin clave y sin tarjeta (5.000 caracteres/día;
  50.000/día con un correo de contacto). Activo desde el inicio.
- **DeepL** — API oficial con tu propia clave (créala en deepl.com/pro-api).
- **LibreTranslate** — se ejecuta en tu propio PC (autoalojado,
  gratis, sin límite de caracteres; por defecto `http://localhost:5000`,
  URL y clave opcional en los servicios). Respaldo de los demás.

### Idiomas compatibles

**Idioma del servidor:** solo inglés (EE. UU.).

**Mi idioma:** los 12 idiomas (locales) que acepta el cliente de
WoW 3.3.5, más turco: ![US flag](https://flagcdn.com/20x15/us.png) inglés (EE. UU.) `enUS`,
![GB flag](https://flagcdn.com/20x15/gb.png) inglés (Reino Unido) `enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) alemán `deDE`,
![ES flag](https://flagcdn.com/20x15/es.png) español (España) `esES`, ![MX flag](https://flagcdn.com/20x15/mx.png) español (México) `esMX`,
![FR flag](https://flagcdn.com/20x15/fr.png) francés `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) italiano `itIT`, ![KR flag](https://flagcdn.com/20x15/kr.png) coreano `koKR`,
![BR flag](https://flagcdn.com/20x15/br.png) portugués (Brasil) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) ruso `ruRU`,
![CN flag](https://flagcdn.com/20x15/cn.png) chino simplificado `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) chino tradicional `zhTW` y
![TR flag](https://flagcdn.com/20x15/tr.png) turco (extra).

### Cómo cambiar el idioma

1. Abre el programa en tu ordenador y, en la pantalla principal,
   elige **Mi idioma** (el tuyo). **Idioma del servidor** se queda
   solo en inglés (EE. UU.).
2. En el juego, escribe `/reload` para que el cambio surta efecto.
3. Listo: el chat entrante se traduce a tu idioma (con el prefijo
   del idioma, como `[PT]`) y lo que escribes sale en inglés.

### Tutorial

Paso a paso en [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### Cómo funciona

- Consola WPF con un proxy local de filtro/caché/glosario en el puerto 8080.
- La carpeta del juego recibe `dinput8.dll` (proxy) y
  `WoWTranslateDirect.dll` (motor), que capturan y reescriben el
  chat dentro del cliente.
- El texto del chat va a DeepL/MyMemory por internet.

### Avisos

- Esto es inyección/hooking en el cliente: pruébalo en tu propio
  servidor, con una copia del cliente. Los servidores de terceros
  pueden castigar su uso.
- El proyecto original no tiene licencia; este fork es una
  adaptación personal.

</details>

<a id="es-mx"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/mx.png" alt="MX flag" width="24" height="18"> Español (México)</h2></summary>

Traductor de chat en tiempo real para WoW 3.3.5: el idioma del
servidor es solo inglés (EE. UU.); el chat del servidor aparece en
tu idioma y lo que escribes sale en inglés. Tu idioma por defecto
es portugués (Brasil).

Sin IA: sin modelo local y sin OpenAI. Solo dos servicios de
traducción, cada uno como respaldo del otro:

- **MyMemory** — gratis, sin clave y sin tarjeta (5,000 caracteres/día;
  50,000/día con un correo de contacto). Activo desde el inicio.
- **DeepL** — API oficial con tu propia clave (créala en deepl.com/pro-api).
- **LibreTranslate** — se ejecuta en tu propia computadora
  (autoalojado, gratis, sin límite de caracteres; por defecto
  `http://localhost:5000`, URL y clave opcional en los servicios).
  Respaldo de los demás.

### Idiomas compatibles

**Idioma del servidor:** solo inglés (EE. UU.).

**Mi idioma:** los 12 idiomas (locales) que acepta el cliente de
WoW 3.3.5, más turco: ![US flag](https://flagcdn.com/20x15/us.png) inglés (EE. UU.) `enUS`,
![GB flag](https://flagcdn.com/20x15/gb.png) inglés (Reino Unido) `enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) alemán `deDE`,
![ES flag](https://flagcdn.com/20x15/es.png) español (España) `esES`, ![MX flag](https://flagcdn.com/20x15/mx.png) español (México) `esMX`,
![FR flag](https://flagcdn.com/20x15/fr.png) francés `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) italiano `itIT`, ![KR flag](https://flagcdn.com/20x15/kr.png) coreano `koKR`,
![BR flag](https://flagcdn.com/20x15/br.png) portugués (Brasil) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) ruso `ruRU`,
![CN flag](https://flagcdn.com/20x15/cn.png) chino simplificado `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) chino tradicional `zhTW` y
![TR flag](https://flagcdn.com/20x15/tr.png) turco (extra).

### Cómo cambiar el idioma

1. Abre el programa en tu computadora y, en la pantalla principal,
   elige **Mi idioma** (el tuyo). **Idioma del servidor** se queda
   solo en inglés (EE. UU.).
2. En el juego, escribe `/reload` para que el cambio surta efecto.
3. Listo: el chat entrante se traduce a tu idioma (con el prefijo
   del idioma, como `[PT]`) y lo que escribes sale en inglés.

### Tutorial

Paso a paso en [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### Cómo funciona

- Consola WPF con un proxy local de filtro/caché/glosario en el puerto 8080.
- La carpeta del juego recibe `dinput8.dll` (proxy) y
  `WoWTranslateDirect.dll` (motor), que capturan y reescriben el
  chat dentro del cliente.
- El texto del chat va a DeepL/MyMemory por internet.

### Avisos

- Esto es inyección/hooking en el cliente: pruébalo en tu propio
  servidor, con una copia del cliente. Los servidores de terceros
  pueden castigar su uso.
- El proyecto original no tiene licencia; este fork es una
  adaptación personal.

</details>

<a id="fr-fr"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/fr.png" alt="FR flag" width="24" height="18"> Français</h2></summary>

Traducteur de chat en temps réel pour WoW 3.3.5 : la langue du
serveur est uniquement l'anglais (États-Unis) ; le chat du serveur
apparaît dans votre langue et ce que vous tapez part en anglais.
Votre langue par défaut est le portugais (Brésil).

Sans IA : aucun modèle local et pas d'OpenAI. Seulement deux
services de traduction, chacun servant de secours à l'autre :

- **MyMemory** — gratuit, sans clé et sans carte (5 000 caractères/jour ;
  50 000/jour avec un e-mail de contact). Actif dès le départ.
- **DeepL** — API officielle avec votre propre clé (à créer sur deepl.com/pro-api).
- **LibreTranslate** — fonctionne sur votre propre PC (auto-hébergé,
  gratuit, sans limite de caractères ; par défaut
  `http://localhost:5000`, URL et clé optionnelle dans les services).
  Remplace les autres en secours.

### Langues prises en charge

**Langue du serveur :** anglais (États-Unis) uniquement.

**Ma langue :** les 12 langues (locales) acceptées par le client
WoW 3.3.5, plus le turc : ![US flag](https://flagcdn.com/20x15/us.png) anglais (États-Unis) `enUS`,
![GB flag](https://flagcdn.com/20x15/gb.png) anglais (Royaume-Uni) `enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) allemand `deDE`,
![ES flag](https://flagcdn.com/20x15/es.png) espagnol (Espagne) `esES`, ![MX flag](https://flagcdn.com/20x15/mx.png) espagnol (Mexique) `esMX`,
![FR flag](https://flagcdn.com/20x15/fr.png) français `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) italien `itIT`, ![KR flag](https://flagcdn.com/20x15/kr.png) coréen `koKR`,
![BR flag](https://flagcdn.com/20x15/br.png) portugais (Brésil) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) russe `ruRU`,
![CN flag](https://flagcdn.com/20x15/cn.png) chinois simplifié `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) chinois traditionnel `zhTW` et
![TR flag](https://flagcdn.com/20x15/tr.png) turc (supplémentaire).

### Changer de langue

1. Ouvrez le programme et, sur l'écran principal, choisissez
   **Ma langue** (la vôtre). **Langue du serveur** reste uniquement
   en anglais (États-Unis).
2. En jeu, tapez `/reload` pour appliquer le changement.
3. Terminé : le chat entrant est traduit dans votre langue (avec le
   préfixe de langue, comme `[PT]`) et ce que vous tapez part en anglais.

### Tutoriel

Étape par étape dans [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### Fonctionnement

- Console WPF avec un proxy local filtre/cache/glossaire sur le port 8080.
- Le dossier du jeu reçoit `dinput8.dll` (proxy) et
  `WoWTranslateDirect.dll` (moteur), qui capturent et réécrivent le
  chat dans le client.
- Le texte du chat part vers DeepL/MyMemory via internet.

### Avertissements

- C'est de l'injection/hooking dans le client : testez-le sur votre
  propre serveur, avec une copie du client. Les serveurs tiers
  peuvent sanctionner son utilisation.
- Le projet d'origine n'a pas de licence ; ce fork est une
  adaptation personnelle.

</details>

<a id="it-it"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/it.png" alt="IT flag" width="24" height="18"> Italiano</h2></summary>

Traduttore di chat in tempo reale per WoW 3.3.5: la lingua del
server è solo inglese (USA); la chat del server appare nella tua
lingua e ciò che scrivi esce in inglese. La tua lingua predefinita
è portoghese (Brasile).

Niente IA: nessun modello locale e niente OpenAI. Solo due servizi
di traduzione, ciascuno come riserva dell'altro:

- **MyMemory** — gratuito, senza chiave e senza carta (5.000 caratteri/giorno;
  50.000/giorno con un'e-mail di contatto). Attivo da subito.
- **DeepL** — API ufficiale con la tua chiave (creala su deepl.com/pro-api).
- **LibreTranslate** — gira sul tuo PC (self-hosted, gratuito,
  senza limite di caratteri; predefinito `http://localhost:5000`,
  URL e chiave opzionale nei servizi). Riserva per gli altri.

### Lingue supportate

**Lingua del server:** solo inglese (USA).

**La mia lingua:** le 12 lingue (locale) accettate dal client
WoW 3.3.5, più il turco: ![US flag](https://flagcdn.com/20x15/us.png) inglese (USA) `enUS`,
![GB flag](https://flagcdn.com/20x15/gb.png) inglese (Regno Unito) `enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) tedesco `deDE`,
![ES flag](https://flagcdn.com/20x15/es.png) spagnolo (Spagna) `esES`, ![MX flag](https://flagcdn.com/20x15/mx.png) spagnolo (Messico) `esMX`,
![FR flag](https://flagcdn.com/20x15/fr.png) francese `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) italiano `itIT`, ![KR flag](https://flagcdn.com/20x15/kr.png) coreano `koKR`,
![BR flag](https://flagcdn.com/20x15/br.png) portoghese (Brasile) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) russo `ruRU`,
![CN flag](https://flagcdn.com/20x15/cn.png) cinese semplificato `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) cinese tradizionale `zhTW` e
![TR flag](https://flagcdn.com/20x15/tr.png) turco (extra).

### Come cambiare lingua

1. Apri il programma e, nella schermata principale, scegli
   **La mia lingua** (la tua). **Lingua del server** resta solo
   inglese (USA).
2. In gioco, scrivi `/reload` perché la modifica abbia effetto.
3. Fatto: la chat in arrivo viene tradotta nella tua lingua (con il
   prefisso della lingua, come `[PT]`) e ciò che scrivi esce in inglese.

### Tutorial

Passo dopo passo in [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### Come funziona

- Console WPF con proxy locale filtro/cache/glossario sulla porta 8080.
- La cartella del gioco riceve `dinput8.dll` (proxy) e
  `WoWTranslateDirect.dll` (motore), che catturano e riscrivono la
  chat dentro il client.
- Il testo della chat va a DeepL/MyMemory via internet.

### Avvisi

- È injection/hooking nel client: provalo sul tuo server, con una
  copia del client. I server di terzi possono punirne l'uso.
- Il progetto originale non ha licenza; questo fork è un
  adattamento personale.

</details>

<a id="ko-kr"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/kr.png" alt="KR flag" width="24" height="18"> 한국어</h2></summary>

WoW 3.3.5용 실시간 채팅 번역기입니다. 서버 언어는 영어(미국)만
지원하며, 서버 채팅은 내 언어로 표시되고 내가 입력한 내용은
영어로 나갑니다. 내 언어의 기본값은 포르투갈어(브라질)입니다.

AI 없음: 로컬 모델도 OpenAI도 없습니다. 서로의 대체 수단이 되는
두 가지 번역 서비스만 사용합니다.

- **MyMemory** — 무료, 키와 카드 불필요(하루 5,000자, 연락처
  이메일 등록 시 하루 50,000자). 바로 활성화됩니다.
- **DeepL** — 본인 키를 사용하는 공식 API(deepl.com/pro-api에서 생성).
- **LibreTranslate** — 내 PC에서 실행(자체 호스팅, 무료, 글자 수
  제한 없음, 기본값 `http://localhost:5000`, URL과 선택 키는
  서비스 관리에서 설정). 다른 서비스의 대체 수단입니다.

### 지원 언어

**서버 언어:** 영어(미국)만.

**내 언어:** WoW 3.3.5 클라이언트가 지원하는 12개 언어(로캘)에
터키어를 더한 것입니다: ![US flag](https://flagcdn.com/20x15/us.png) 영어(미국) `enUS`,
![GB flag](https://flagcdn.com/20x15/gb.png) 영어(영국) `enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) 독일어 `deDE`,
![ES flag](https://flagcdn.com/20x15/es.png) 스페인어(스페인) `esES`, ![MX flag](https://flagcdn.com/20x15/mx.png) 스페인어(멕시코) `esMX`,
![FR flag](https://flagcdn.com/20x15/fr.png) 프랑스어 `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) 이탈리아어 `itIT`, ![KR flag](https://flagcdn.com/20x15/kr.png) 한국어 `koKR`,
![BR flag](https://flagcdn.com/20x15/br.png) 포르투갈어(브라질) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) 러시아어 `ruRU`,
![CN flag](https://flagcdn.com/20x15/cn.png) 중국어 간체 `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) 중국어 번체 `zhTW`,
![TR flag](https://flagcdn.com/20x15/tr.png) 터키어(추가).

### 언어 변경 방법

1. 프로그램을 열고 메인 화면에서 **내 언어**를 선택하세요.
   **서버 언어**는 영어(미국)로만 유지됩니다.
2. 게임에서 `/reload`를 입력하면 변경 사항이 적용됩니다.
3. 완료: 들어오는 채팅은 내 언어로 번역되고(`[PT]` 같은 언어
   접두사 표시), 내가 입력한 내용은 영어로 나갑니다.

### 튜토리얼

단계별 설명은 [`docs/TUTORIAL.md`](docs/TUTORIAL.md)에 있습니다.

### 작동 방식

- 포트 8080에서 로컬 필터/캐시/용어집 프록시를 사용하는 WPF 콘솔.
- 게임 폴더에 `dinput8.dll`(프록시)과
  `WoWTranslateDirect.dll`(엔진)이 들어가 클라이언트 안에서 채팅을
  캡처하고 다시 씁니다.
- 채팅 텍스트는 인터넷을 통해 DeepL/MyMemory로 전송됩니다.

### 경고

- 이는 클라이언트에 대한 인젝션/후킹입니다. 클라이언트 복사본으로
  본인 서버에서 테스트하세요. 타사 서버에서는 사용이 처벌받을 수
  있습니다.
- 원본 프로젝트에는 라이선스가 없으며, 이 포크는 개인용
  적응 버전입니다.

</details>

<a id="pt-br"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/br.png" alt="BR flag" width="24" height="18"> Português (Brasil)</h2></summary>

Tradutor de chat em tempo real para WoW 3.3.5: o idioma do servidor
é somente inglês (EUA); o chat do servidor aparece no seu idioma e
o que você digita sai em inglês. Seu idioma padrão é português
(Brasil).

Sem IA: sem modelo local e sem OpenAI. Só dois serviços de
tradução, um como reserva do outro:

- **MyMemory** — gratuito, sem chave e sem cartão (5.000 caracteres/dia;
  50.000/dia com um e-mail de contato). Ativo desde o início.
- **DeepL** — API oficial com a sua própria chave (crie em deepl.com/pro-api).
- **LibreTranslate** — roda no seu próprio PC (self-hosted,
  gratuito, sem limite de caracteres; padrão `http://localhost:5000`,
  URL e chave opcional em Gerenciar serviços). Reserva dos outros.

### Idiomas suportados

**Idioma do servidor:** somente inglês (EUA).

**Meu idioma:** os 12 idiomas (locales) que o cliente WoW 3.3.5
aceita, mais turco: ![US flag](https://flagcdn.com/20x15/us.png) inglês (EUA) `enUS`,
![GB flag](https://flagcdn.com/20x15/gb.png) inglês (Reino Unido) `enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) alemão `deDE`,
![ES flag](https://flagcdn.com/20x15/es.png) espanhol (Espanha) `esES`, ![MX flag](https://flagcdn.com/20x15/mx.png) espanhol (México) `esMX`,
![FR flag](https://flagcdn.com/20x15/fr.png) francês `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) italiano `itIT`, ![KR flag](https://flagcdn.com/20x15/kr.png) coreano `koKR`,
![BR flag](https://flagcdn.com/20x15/br.png) português (Brasil) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) russo `ruRU`,
![CN flag](https://flagcdn.com/20x15/cn.png) chinês simplificado `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) chinês tradicional `zhTW` e
![TR flag](https://flagcdn.com/20x15/tr.png) turco (extra).

### Como trocar o idioma

1. Abra o programa e, na tela principal, escolha **Meu idioma**
   (o seu). **Idioma do servidor** fica somente inglês (EUA).
2. No jogo, digite `/reload` para a troca valer.
3. Pronto: o chat que chega é traduzido para o seu idioma (com o
   prefixo do idioma, como `[PT]`) e o que você digita sai em inglês.

### Tutorial de instalação (passo a passo)

1. **Baixe** o ZIP na [Release mais recente](https://github.com/DesconCore/WoWTranslateControl/releases/latest)
   (download público, sem precisar logar no GitHub).
2. **Extraia** numa pasta própria (ex.: `C:\WoWTranslateControl`),
   **não** dentro da pasta do jogo. Ao atualizar, extraia por cima
   mantendo o `settings.json`.
3. **Feche o WoW** e abra o `WoWTranslateControl.exe`.
4. **Escolha Meu idioma** (padrão português (Brasil)); o idioma do
   servidor é somente inglês (EUA).
5. **Serviço:** o **MyMemory** já vem ativo e gratuito, sem chave
   (50.000 caracteres/dia com um e-mail de contato em **Gerenciar
   serviços**). DeepL (sua chave) e LibreTranslate (no seu PC) são
   opcionais e servem de reserva um do outro.
6. **Pasta do jogo:** selecione a pasta do WoW 3.3.5 (a que tem o
   `Wow.exe`); a DLL de tradução é implantada sozinha, com backup.
7. **Jogue:** abra o WoW; o chat em inglês aparece em português
   (`[PT]`) e o que você digita sai em inglês (`[EN]`). Se o jogo já
   estava aberto, feche e abra de novo pra DLL nova carregar.
8. **Opcional — LibreTranslate grátis e sem limite:** dê dois cliques
   no `install-libretranslate.bat`, ao lado do `.exe`, e **deixe a
   janela preta aberta enquanto joga** (fechar desliga). Depois
   teste/selecione o LibreTranslate em **Gerenciar serviços**.

Tutorial completo: [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### Como funciona

- Console WPF com proxy local de filtro/cache/glossário na porta 8080.
- A pasta do jogo recebe `dinput8.dll` (proxy) e
  `WoWTranslateDirect.dll` (motor), que capturam e reescrevem o
  chat dentro do cliente.
- O texto do chat vai para DeepL/MyMemory pela internet.

### Avisos

- Isso é injeção/hooking no cliente: teste no seu próprio servidor,
  com uma cópia do cliente. Servidores de terceiros podem punir o uso.
- O projeto original não tem licença; este fork é uma adaptação pessoal.

</details>

<a id="ru-ru"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/ru.png" alt="RU flag" width="24" height="18"> Русский</h2></summary>

Переводчик чата в реальном времени для WoW 3.3.5: язык сервера —
только английский (США); чат сервера показывается на вашем языке,
а то, что вы печатаете, уходит на английском. Ваш язык по
умолчанию — португальский (Бразилия).

Без ИИ: без локальной модели и без OpenAI. Только два сервиса
перевода, каждый как запасной для другого:

- **MyMemory** — бесплатно, без ключа и без карты (5 000 символов/день;
  50 000/день с контактным e-mail). Активен сразу.
- **DeepL** — официальный API с вашим собственным ключом (создать на deepl.com/pro-api).
- **LibreTranslate** — работает на вашем ПК (self-hosted, бесплатно,
  без лимита символов; по умолчанию `http://localhost:5000`, URL и
  необязательный ключ — в управлении службами). Запасной вариант.

### Поддерживаемые языки

**Язык сервера:** только английский (США).

**Мой язык:** 12 языков (локалей), которые принимает клиент
WoW 3.3.5, плюс турецкий: ![US flag](https://flagcdn.com/20x15/us.png) английский (США) `enUS`,
![GB flag](https://flagcdn.com/20x15/gb.png) английский (Великобритания) `enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) немецкий `deDE`,
![ES flag](https://flagcdn.com/20x15/es.png) испанский (Испания) `esES`, ![MX flag](https://flagcdn.com/20x15/mx.png) испанский (Мексика) `esMX`,
![FR flag](https://flagcdn.com/20x15/fr.png) французский `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) итальянский `itIT`, ![KR flag](https://flagcdn.com/20x15/kr.png) корейский
`koKR`, ![BR flag](https://flagcdn.com/20x15/br.png) португальский (Бразилия) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) русский `ruRU`,
![CN flag](https://flagcdn.com/20x15/cn.png) китайский упрощённый `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) китайский традиционный
`zhTW` и ![TR flag](https://flagcdn.com/20x15/tr.png) турецкий (дополнительно).

### Как сменить язык

1. Откройте программу и на главном экране выберите **Мой язык**
   (ваш). **Язык сервера** остаётся только английским (США).
2. В игре введите `/reload`, чтобы изменение вступило в силу.
3. Готово: входящий чат переводится на ваш язык (с префиксом языка,
   например `[PT]`), а то, что вы печатаете, уходит на английском.

### Руководство

Пошагово в [`docs/TUTORIAL.md`](docs/TUTORIAL.md).

### Как это работает

- Консоль WPF с локальным прокси фильтра/кэша/глоссария на порту 8080.
- Папка игры получает `dinput8.dll` (прокси) и
  `WoWTranslateDirect.dll` (движок), которые перехватывают и
  переписывают чат внутри клиента.
- Текст чата отправляется в DeepL/MyMemory через интернет.

### Предупреждения

- Это инъекция/хукинг в клиент: тестируйте на своём сервере, с
  копией клиента. Сторонние серверы могут наказывать за использование.
- У исходного проекта нет лицензии; этот форк — персональная адаптация.

</details>

<a id="zh-cn"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/cn.png" alt="CN flag" width="24" height="18"> 简体中文</h2></summary>

WoW 3.3.5 实时聊天翻译器：服务器语言只有英语（美国）；服务器聊天
会以你的语言显示，你输入的内容会以英语发出。你的语言默认为
葡萄牙语（巴西）。

无 AI：没有本地模型，也没有 OpenAI。只有两个翻译服务，
互为备用：

- **MyMemory** — 免费，无需密钥和银行卡（每天 5,000 字符；
  填写联系邮箱后每天 50,000 字符）。开箱即用。
- **DeepL** — 使用你自己密钥的官方 API（在 deepl.com/pro-api 创建）。
- **LibreTranslate** — 在你自己的电脑上运行（自托管，免费，无字符
  限制；默认 `http://localhost:5000`，URL 和可选密钥在服务管理中
  设置）。作为其他服务的备用。

### 支持的语言

**服务器语言：** 只有英语（美国）。

**我的语言：** WoW 3.3.5 客户端接受的 12 种语言（区域），
外加土耳其语：![US flag](https://flagcdn.com/20x15/us.png) 英语（美国）`enUS`、![GB flag](https://flagcdn.com/20x15/gb.png) 英语（英国）`enGB`、
![DE flag](https://flagcdn.com/20x15/de.png) 德语 `deDE`、![ES flag](https://flagcdn.com/20x15/es.png) 西班牙语（西班牙）`esES`、
![MX flag](https://flagcdn.com/20x15/mx.png) 西班牙语（墨西哥）`esMX`、![FR flag](https://flagcdn.com/20x15/fr.png) 法语 `frFR`、![IT flag](https://flagcdn.com/20x15/it.png) 意大利语 `itIT`、
![KR flag](https://flagcdn.com/20x15/kr.png) 韩语 `koKR`、![BR flag](https://flagcdn.com/20x15/br.png) 葡萄牙语（巴西）`ptBR`、![RU flag](https://flagcdn.com/20x15/ru.png) 俄语 `ruRU`、
![CN flag](https://flagcdn.com/20x15/cn.png) 简体中文 `zhCN`、![TW flag](https://flagcdn.com/20x15/tw.png) 繁体中文 `zhTW` 和 ![TR flag](https://flagcdn.com/20x15/tr.png) 土耳其语（额外）。

### 如何更改语言

1. 打开程序，在主界面选择**我的语言**（你的语言）。
   **服务器语言**保持只有英语（美国）。
2. 在游戏中输入 `/reload` 使更改生效。
3. 完成：收到的聊天会翻译成你的语言（带语言前缀，如 `[PT]`），
   你输入的内容会以英语发出。

### 教程

分步说明见 [`docs/TUTORIAL.md`](docs/TUTORIAL.md)。

### 工作原理

- WPF 控制台，在 8080 端口运行本地过滤/缓存/术语表代理。
- 游戏文件夹会放入 `dinput8.dll`（代理）和
  `WoWTranslateDirect.dll`（引擎），在客户端内捕获并重写聊天。
- 聊天文本通过互联网发送到 DeepL/MyMemory。

### 警告

- 这是对客户端的注入/钩子：在你自己的服务器上用客户端副本测试。
  第三方服务器可能会处罚使用行为。
- 原项目没有许可证；此 fork 是个人改编版。

</details>

<a id="zh-tw"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/tw.png" alt="TW flag" width="24" height="18"> 繁體中文</h2></summary>

WoW 3.3.5 即時聊天翻譯器：伺服器語言只有英語（美國）；伺服器聊天
會以你的語言顯示，你輸入的內容會以英語送出。你的語言預設為
葡萄牙語（巴西）。

無 AI：沒有本地模型，也沒有 OpenAI。只有兩個翻譯服務，
互為備用：

- **MyMemory** — 免費，無需金鑰和信用卡（每天 5,000 字元；
  填寫聯絡電子郵件後每天 50,000 字元）。開箱即用。
- **DeepL** — 使用你自己金鑰的官方 API（在 deepl.com/pro-api 建立）。
- **LibreTranslate** — 在你自己的電腦上運行（自託管，免費，無字元
  限制；預設 `http://localhost:5000`，URL 和可選金鑰在服務管理中
  設定）。作為其他服務的備用。

### 支援的語言

**伺服器語言：** 只有英語（美國）。

**我的語言：** WoW 3.3.5 用戶端接受的 12 種語言（地區），
外加土耳其語：![US flag](https://flagcdn.com/20x15/us.png) 英語（美國）`enUS`、![GB flag](https://flagcdn.com/20x15/gb.png) 英語（英國）`enGB`、
![DE flag](https://flagcdn.com/20x15/de.png) 德語 `deDE`、![ES flag](https://flagcdn.com/20x15/es.png) 西班牙語（西班牙）`esES`、
![MX flag](https://flagcdn.com/20x15/mx.png) 西班牙語（墨西哥）`esMX`、![FR flag](https://flagcdn.com/20x15/fr.png) 法語 `frFR`、![IT flag](https://flagcdn.com/20x15/it.png) 義大利語 `itIT`、
![KR flag](https://flagcdn.com/20x15/kr.png) 韓語 `koKR`、![BR flag](https://flagcdn.com/20x15/br.png) 葡萄牙語（巴西）`ptBR`、![RU flag](https://flagcdn.com/20x15/ru.png) 俄語 `ruRU`、
![CN flag](https://flagcdn.com/20x15/cn.png) 簡體中文 `zhCN`、![TW flag](https://flagcdn.com/20x15/tw.png) 繁體中文 `zhTW` 和 ![TR flag](https://flagcdn.com/20x15/tr.png) 土耳其語（額外）。

### 如何變更語言

1. 開啟程式，在主畫面選擇**我的語言**（你的語言）。
   **伺服器語言**保持只有英語（美國）。
2. 在遊戲中輸入 `/reload` 使變更生效。
3. 完成：收到的聊天會翻譯成你的語言（帶語言前綴，如 `[PT]`），
   你輸入的內容會以英語送出。

### 教學

逐步說明見 [`docs/TUTORIAL.md`](docs/TUTORIAL.md)。

### 運作方式

- WPF 主控台，在 8080 連接埠執行本地過濾/快取/術語表代理。
- 遊戲資料夾會放入 `dinput8.dll`（代理）和
  `WoWTranslateDirect.dll`（引擎），在用戶端內擷取並重寫聊天。
- 聊天文字透過網際網路傳送到 DeepL/MyMemory。

### 警告

- 這是對用戶端的注入/鉤子：在你自己的伺服器上用用戶端副本測試。
  第三方伺服器可能會處罰使用行為。
- 原專案沒有授權；此 fork 是個人改編版。

</details>

<a id="tr-tr"></a>

<details>
<summary><h2><img src="https://flagcdn.com/24x18/tr.png" alt="TR flag" width="24" height="18"> Türkçe</h2></summary>

WoW 3.3.5 için gerçek zamanlı sohbet çevirmeni: sunucu dili
yalnızca İngilizce (ABD); sunucu sohbeti senin dilinde görünür ve
yazdıkların İngilizce gider. Dilin varsayılan olarak Portekizce
(Brezilya).

Yapay zekâ yok: yerel model yok, OpenAI yok. Birbirinin yedeği
olan yalnızca iki çeviri servisi:

- **MyMemory** — ücretsiz, anahtarsız ve kartsız (günde 5.000 karakter;
  iletişim e-postasıyla günde 50.000). Hemen aktif.
- **DeepL** — kendi anahtarınla resmi API (deepl.com/pro-api adresinden oluştur).
- **LibreTranslate** — kendi bilgisayarında çalışır (self-hosted,
  ücretsiz, karakter sınırı yok; varsayılan `http://localhost:5000`,
  URL ve isteğe bağlı anahtar hizmet yönetiminde). Diğerlerinin yedeği.

### Desteklenen diller

**Sunucu dili:** yalnızca İngilizce (ABD).

**Benim dilim:** WoW 3.3.5 istemcisinin kabul ettiği 12 dil
(yerel ayar) artı Türkçe: ![US flag](https://flagcdn.com/20x15/us.png) İngilizce (ABD) `enUS`,
![GB flag](https://flagcdn.com/20x15/gb.png) İngilizce (Birleşik Krallık) `enGB`, ![DE flag](https://flagcdn.com/20x15/de.png) Almanca `deDE`,
![ES flag](https://flagcdn.com/20x15/es.png) İspanyolca (İspanya) `esES`, ![MX flag](https://flagcdn.com/20x15/mx.png) İspanyolca (Meksika) `esMX`,
![FR flag](https://flagcdn.com/20x15/fr.png) Fransızca `frFR`, ![IT flag](https://flagcdn.com/20x15/it.png) İtalyanca `itIT`, ![KR flag](https://flagcdn.com/20x15/kr.png) Korece `koKR`,
![BR flag](https://flagcdn.com/20x15/br.png) Portekizce (Brezilya) `ptBR`, ![RU flag](https://flagcdn.com/20x15/ru.png) Rusça `ruRU`,
![CN flag](https://flagcdn.com/20x15/cn.png) Basitleştirilmiş Çince `zhCN`, ![TW flag](https://flagcdn.com/20x15/tw.png) Geleneksel Çince `zhTW` ve
![TR flag](https://flagcdn.com/20x15/tr.png) Türkçe (ekstra).

### Dil nasıl değiştirilir

1. Programı aç ve ana ekranda **Benim dilim** (senin dilin)
   seçeneğini seç. **Sunucu dili** yalnızca İngilizce (ABD) kalır.
2. Oyunda değişikliğin geçerli olması için `/reload` yaz.
3. Tamam: gelen sohbet senin diline çevrilir (dil önekiyle,
   örneğin `[PT]`) ve yazdıkların İngilizce gider.

### Kılavuz

Adım adım [`docs/TUTORIAL.md`](docs/TUTORIAL.md) dosyasında.

### Nasıl çalışır

- 8080 bağlantı noktasında yerel filtre/önbellek/sözlük vekili
  olan WPF konsolu.
- Oyun klasörü `dinput8.dll` (vekil) ve `WoWTranslateDirect.dll`
  (motor) alır; bunlar sohbeti istemcinin içinde yakalayıp yeniden yazar.
- Sohbet metni internet üzerinden DeepL/MyMemory'ye gider.

### Uyarılar

- Bu, istemciye enjeksiyon/hooking'dir: kendi sunucunda, istemcinin
  bir kopyasıyla test et. Üçüncü taraf sunucular kullanımı
  cezalandırabilir.
- Orijinal projenin lisansı yok; bu fork kişisel bir uyarlamadır.

</details>
