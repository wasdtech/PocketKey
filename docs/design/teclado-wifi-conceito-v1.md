# Teclado Wi-Fi · Conceito visual v1

[Imagem de referência](teclado-wifi-conceito-v1.png). Gerada com o ImageGen integrado do GPT.

## Direção visual proposta

| Elemento | Referência |
| --- | --- |
| Fundo | Grafite azulado `#111A22` |
| Superfícies | Azul-petróleo escuro `#182731` e `#22343F` |
| Ação principal | Verde-menta `#91F1CD` com texto escuro |
| Texto | Branco suave para ações e estados principais, cinza azulado para detalhes |
| Ícones | Traços simples acompanhados dos rótulos das ações |

A tela inicial do Android dá destaque ao PC já pareado. A tela conectada mostra o estado da sessão e deixa **Ao vivo**, **Revisar** e **Teclas do PC** à mão. No Windows, conexão e seleção de rede ficam juntas, com o QR em um cartão de alto contraste e os controles de sessão no rodapé.

O endereço IP e o QR da imagem são exemplos. Na interface real, o aplicativo mostra o endereço selecionado e gera o código da sessão. O teclado ilustrado na tela Android representa o teclado do aparelho. Para janelas estreitas e escalas maiores no Windows, a composição horizontal pode virar uma coluna. No Android, a área de texto e as ações precisam permanecer acessíveis com o teclado aberto e a fonte ampliada.

## Prompt utilizado

```text
Use case: ui-mockup. Create a polished high-fidelity concept board for the existing original app Teclado Wi-Fi, a local network keyboard that turns an Android phone into a keyboard for a Windows PC. This is an app redesign reference for implementation, suitable for a designer and engineer, not an ad. Render a landscape composition, ideally 3:2, front-on, with sharp readable flat interface mockups. Center three flat screens in one row with ample breathing space: Android connect screen, Android connected keyboard screen, and one wider native Windows desktop app window, slightly higher priority. Use a muted dark blue-gray backdrop behind the screens only. No device hardware mockups, people, photos, extra captions, legends, brand logos, big outer title, marketing copy, or invented features. Use spartan high quality product design, with a shared graphite/navy brand, restrained mint highlight, and soft-white readable contrast. Deep charcoal/navy app background #111A22, layered solid slate surfaces #182731 and #22343F, mint primary #91F1CD with dark lettering, warm white for main text, muted blue-gray for secondary captions, restrained borders, moderate rounded panels around 14px. Precision alignment, consistent icon strokes, practical proportions for an actual built WinForms/Android utility. A simple line icon suggests a keyboard and a connection. Typography akin to Manrope or an understated geometric sans serif, one unmistakable primary action per screen, generous touch targets. Keep visible strings exactly in Brazilian Portuguese as listed, and suppress extraneous small copy.
Android connect screen: top app name “Teclado Wi-Fi”. A single saved device card with monitor icon, “Meu PC”, small status “Pronto para conectar” and prominent mint button “Conectar ao meu PC”. Secondary outlined row “Escanear QR code”, quiet action “Colar código de pareamento”. An unobtrusive bottom row “Atualizações”.
Android connected screen: compact app header “Teclado Wi-Fi”, mint status dot and “Conectado ao PC”. Segmented choice “Ao vivo” (selected) and “Revisar”. Main comfortable bordered editor labeled “Digitação ao vivo” with example “Olá! Estou digitando pelo celular.” Under editor a shortcut strip with three matching touch buttons “Enter”, “Apagar”, “Novo campo” and a prominent secondary control “Teclas do PC”. Small plain “Desconectar” action at bottom. Show a neat generic Android keyboard only in the bottom portion if it fits naturally, it must not hide controls or shrink the text.
Windows window: subtle realistic title bar with ordinary minimize/maximize/close symbols and the app name “Teclado Wi-Fi”. Within app, a calm wide horizontal arrangement: left workspace shows readable status “Aguardando conexão” and an address selector labeled “Rede local” containing the example “192.168.1.20”, primary “Gerar QR code”, secondary “Copiar código”; right area presents a crisp black and white illustrated QR placeholder aligned in a white card with label “Parear celular”. Lower footer separated by a fine border with understated buttons “Pausar”, “Remover celular” and “Atualizações”. The QR is an illustration only. Good hierarchy, no duplicated headings, do not use title artwork, waves or heavy gradients. The design should feel premium yet calm and feasible as a utility on Windows and Android.
```

