# PocketKey

**Português** | [English](README.en.md)

Use o teclado do seu Android para digitar no Windows pela rede local. Os dois aparelhos se pareiam por QR code, a conexão é cifrada com TLS e nada passa por servidores externos.

![PocketKey no Windows e no Android](docs/design/pocketkey-telas.png)

**Baixar a última versão:** [Windows (MSI)](https://github.com/wasdtech/PocketKey/releases/latest/download/PocketKey-Windows.msi) · [Android (APK)](https://github.com/wasdtech/PocketKey/releases/latest/download/PocketKey-Android.apk) · [Todas as versões](https://github.com/wasdtech/PocketKey/releases)

## Recursos

- **Digitação ao vivo.** O que você escreve no celular aparece no campo ativo do PC, com correções e autocompletar do teclado do Android.
- **Revisar antes de enviar.** Escreva, cole ou dite um texto inteiro e envie de uma vez.
- **Teclas do PC.** Setas, Home, End, Tab, Esc, Delete e atalhos de copiar, colar, recortar, desfazer e refazer.
- **Pareamento seguro.** QR com validade de cinco minutos e código de quatro dígitos conferido nos dois aparelhos. Sem câmera, dá para colar o código.
- **Reconexão em um toque.** O celular lembra o PC pareado.
- **Atualização assinada.** Os dois apps verificam a assinatura dos pacotes publicados aqui antes de instalar.
- **Onze idiomas.** Português (Brasil), inglês, espanhol, francês, alemão, chinês simplificado, chinês tradicional, hindi, árabe (da direita para a esquerda), russo e japonês. Cada app segue o idioma do sistema e pode ser trocado em **Idioma (Language)**.

## Requisitos

| Windows | Android |
| --- | --- |
| Windows 10 ou 11 com .NET Framework 4.8 | Android 6 ou superior, com câmera para ler o QR (opcional) |

Os dois aparelhos precisam estar na mesma rede local.

## Como começar

1. Instale o MSI no Windows e o APK no Android.
2. No Windows, clique em **Gerar QR code**. No Android, toque em **Escanear QR code**.
3. Confira se o código de quatro dígitos é igual nos dois aparelhos e clique em **Confirmar código** no PC.
4. Clique no campo onde quer escrever no Windows e digite pelo celular.

O [guia completo](LEIA-ME.md) explica a instalação, o pareamento sem câmera, as atualizações e a remoção.

> **Aviso do Windows ao instalar.** O instalador ainda não tem assinatura Authenticode, então o SmartScreen pode mostrar *"O Windows protegeu o computador"*. Confira o hash do arquivo em `SHA256SUMS.txt`, na página da versão, e escolha **Mais informações → Executar assim mesmo**.

## Segurança e privacidade

- O texto vai direto do celular para o PC por TLS, autenticado pelo certificado do PC que vem no QR.
- Nada é salvo nem enviado para a internet. O app só acessa o GitHub quando você pede para verificar atualizações.
- O PC pode pausar a recepção, remover o celular autorizado a qualquer momento e bloqueia a digitação quando o Windows é bloqueado.

Os controles estão no [modelo de ameaças](docs/modelo-ameacas.md). Para relatar uma vulnerabilidade, siga a [política de segurança](SECURITY.md) e não abra uma issue pública.

## Documentação

- [Guia de uso](LEIA-ME.md)
- [Telas e navegação](docs/design/pocketkey.md)
- [Arquitetura](docs/arquitetura.md) · [Protocolo](docs/protocolo.md)
- [Atualizações e geração de pacotes](docs/atualizacoes.md)

## Compilar

O build roda no Windows com .NET 8, JDK 21, Android SDK Platform 35 e Build Tools 36.0.0:

```powershell
.\build.ps1 -AndroidSdk "$env:LOCALAPPDATA\Android\Sdk"
```

Para um APK de teste, sem a chave de distribuição, use `-Target Android -SigningMode Development`. Os detalhes estão na seção [Compilação do guia](LEIA-ME.md#compilação).

## Licença

O PocketKey é distribuído sob a [licença MIT](LICENSE). Os componentes de terceiros mantêm as próprias licenças: [QRCoder](https://github.com/codebude/QRCoder) (MIT) no Windows e [ZXing](https://github.com/zxing/zxing) (Apache 2.0) no Android. No app, os textos das licenças ficam em **Sobre e licenças**.

Use o PocketKey só em computadores que você tem permissão para controlar.

## Privacidade

O PocketKey não coleta dados pessoais e não tem servidores próprios. O texto vai do celular direto para o PC pela rede local, cifrado. Veja a [política de privacidade](PRIVACIDADE.md).
