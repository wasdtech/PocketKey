# PocketKey

**Português** | [English](GUIDE.md)

Use o teclado do Android para digitar na janela ativa do Windows pela rede local.

**Versão 0.9.2.** Os dois apps ganharam a tela **Sobre e licenças**, com o resumo de privacidade e as licenças do PocketKey e das bibliotecas que ele usa, e a política de privacidade está em [PRIVACIDADE.md](PRIVACIDADE.md). Na 0.9.1, a conexão ficou mais fácil de entender e de retomar: quando o celular não alcança o PC, ele diz o motivo provável e oferece **Tentar de novo**, reconecta sozinho ao voltar para o app e avisa quando o Windows está bloqueado ou a janela ativa roda como administrador. O PC avisa sobre rede Pública e Firewall, retoma sozinho quando a rede volta e abre de novo depois de uma atualização. O celular ganhou o **Modo senha**, e os dois apps mostram a contagem da confirmação. A 0.9.0 trouxe o menu **Idioma (Language)**: os dois apps ganharam o menu **Idioma (Language)**, com onze idiomas, e seguem o idioma do sistema na primeira abertura. A versão também traz as correções da auditoria: o foco volta à janela anterior depois do pareamento, o QR só aceita endereços da rede local e o teclado do celular não aprende o que é digitado para o PC. A 0.8.2 trouxe o ícone próprio no Windows, e a 0.8.1 refinou a interface nas duas plataformas: visor na leitura do QR, contagem de validade do convite no Windows e sessão mantida por 30 segundos fora do app no Android. Em **Atualizações → Verificar atualizações**, o PocketKey consulta as versões publicadas no GitHub. O download e a instalação pedem confirmação. O painel **Teclas do PC** reúne as setas e as ações de edição. Com o celular e o PC atualizados, você também pode recortar e refazer no aplicativo aberto no Windows. Veja o [teclado no Android](docs/design/android-teclado.png), o [painel de atalhos](docs/design/android-atalhos.png) e a [janela de conexão no Windows](docs/design/windows-conexao.png).

**Para uma instalação nova:** [Windows](https://github.com/wasdtech/PocketKey/releases/latest/download/PocketKey-Windows.msi) · [Android](https://github.com/wasdtech/PocketKey/releases/latest/download/PocketKey-Android.apk)

## Instalação

1. No Windows 10 ou 11, encerre a versão anterior pela bandeja com **Sair**. Abra o MSI ou EXE do PocketKey. Os dois usam o mesmo pacote e criam um atalho chamado **PocketKey** no menu Iniciar. O Windows precisa do .NET Framework 4.8 ou superior.
2. Copie o APK do PocketKey para um Android 6 ou superior e abra o arquivo para instalar. Quando solicitado pelo Android, permita a instalação de apps para o aplicativo que abriu o APK.
3. Conecte os dois aparelhos à mesma rede local. O PC também pode usar um cabo conectado ao mesmo roteador. Se o Firewall do Windows pedir permissão, permita o PocketKey nas redes privadas.
4. No Windows, clique em **Gerar QR code**. No Android, toque em **Escanear QR code**, permita o acesso à câmera e aponte para o código na tela do PC.
5. O Android mostra **Aguardando confirmação** e o código de quatro dígitos. Confira se ele é igual ao do Windows e clique em **Confirmar código**. Clique onde quer escrever no PC e digite pelo celular.
6. Da próxima vez, com o PocketKey ativo no PC e na mesma rede, abra o app do Android e toque em **Conectar ao meu PC**.

Para instalar o atualizador pela primeira vez, abra o APK ou MSI desta distribuição sobre a instalação anterior. No Android, confirme **Atualizar**. Se houver conflito de assinatura, mantenha o app instalado e confira se abriu o APK de distribuição. A versão com `Development` no nome usa uma assinatura de teste.

### Atualizar por arquivo

Em **Atualizações → Importar arquivo**, escolha o pacote do seu sistema. Confira a versão e confirme no instalador. Quem usa o atualizador da 0.6 ou da 0.6.1 pode importar a versão atual diretamente. Os pacotes `PocketKey-Windows-<versão>.twupdate` e `PocketKey-Android-<versão>.twupdate` ficam na [página da última versão](https://github.com/wasdtech/PocketKey/releases/latest).

Quem usa a 0.7, 0.7.1 ou 0.7.2 também pode importar esses pacotes diretamente. Se **Recortar** e **Refazer** ainda não aparecerem, confira a versão em **Atualizações** nos dois aparelhos e reconecte o celular.

Se o PC mostrar mais de um endereço, selecione o endereço da rede em que o celular está, clique em **Retomar** e gere um QR. Se o endereço do PC mudar, pareie de novo para o celular lembrar o endereço novo.

### Parear sem a câmera

Gere o QR no Windows e clique em **Copiar código**. Transfira o código completo somente para o Android que vai parear. No celular, toque em **Colar código do convite**, cole o conteúdo e toque em **Conectar com este código**. Compare e confirme os quatro dígitos no PC como no pareamento pela câmera. O convite também vence em cinco minutos quando usado dessa forma.

### Trocar o idioma

Os dois apps estão em português (Brasil), inglês, espanhol, francês, alemão, chinês simplificado, chinês tradicional, hindi, árabe, russo e japonês. Na primeira abertura, cada app segue o idioma do sistema quando ele está nessa lista. Nos outros casos, abre em português. Para trocar, use **Idioma (Language)** na tela inicial do Android ou no botão **Atualizações** e no menu da bandeja do Windows. A troca vale na hora e fica salva no aparelho: no Android, nas preferências do app, e no Windows, em `%LOCALAPPDATA%\TecladoWiFi\language.txt`. Em árabe, as telas e os menus passam a ler da direita para a esquerda. Os códigos de convite e de confirmação continuam da esquerda para a direita.

### Remover no Windows

Saia do PocketKey pela bandeja. Abra **Configurações → Aplicativos → Aplicativos instalados** (ou **Aplicativos e recursos** no Windows 10), procure **PocketKey** e selecione **Desinstalar**. Para revogar o celular antes de remover o app, use **Celular → Remover celular**. O pareamento fica guardado no perfil para uma possível reinstalação.

## Durante a sessão

- O texto é enviado diretamente ao PC por uma conexão TLS autenticada com o QR code. O aplicativo não salva o texto nem envia dados a um servidor externo.
- Cada QR code vale por cinco minutos e permite concluir um único pareamento. Aprovar outro celular substitui o anterior.
- Para cancelar só o convite, abra **Celular → Cancelar convite**, o botão **Cancelar convite** ao lado do QR no Windows ou pressione **Esc** com a janela do PocketKey em foco.
- **Pausar** encerra a conexão atual e cancela o QR. **Retomar** volta a aceitar seu celular. Bloquear o Windows também pausa o PocketKey e exige **Retomar** depois do desbloqueio.
- **Celular → Remover celular** no Windows revoga a autorização. **Meu PC → Esquecer PC** no Android apaga a credencial daquele telefone.
- A tela do celular acompanha o que você escreve pelo app. Para corrigir palavras enviadas ao Windows, mantenha o cursor no final do texto enquanto estiver digitando pelo celular.
- A digitação funciona em campos de texto comuns. Telas protegidas do Windows e aplicativos executados como administrador podem recusar a entrada.
- Se a rede cair enquanto você escreve, confira o campo no Windows antes de digitar o mesmo trecho novamente.
- Esta versão é um protótipo. O instalador do Windows não tem assinatura Authenticode e o APK é assinado com uma chave própria do projeto.

## Revisar um texto ou usar atalhos

- Em **Revisar**, escreva, cole ou dite com o teclado do Android. Escolha o campo no Windows e toque em **Enviar ao PC**. O limite é 4.096 bytes em UTF‑8 por envio. Use um campo de várias linhas quando o rascunho tiver quebras de linha. O Windows pode tratar Enter e Tab como ações do formulário.
- Se a confirmação do envio se perder, o Android conserva o rascunho em memória enquanto o app estiver aberto. Confira se o texto chegou antes de enviá-lo de novo.
- Em **Teclas do PC**, use **Navegação** para Tab, Shift+Tab, Esc, setas, Home e End, ou **Edição** para Delete e Ctrl+A/C/V/Z. Com os dois apps na 0.7.2, Recortar envia Ctrl+X e Refazer envia Ctrl+Y. **Ctrl+V** cola o conteúdo da área de transferência do Windows.
- Ao trocar de campo manualmente no PC, toque em **Novo campo** no modo ao vivo. Isso zera a referência de autocorreção no celular e mantém o texto que já está no Windows.

## Compilação

Em um Windows com .NET 8 ou superior, JDK 21, Android SDK Platform 35 e Android Build Tools 36.0.0:

```powershell
.\build.ps1 -AndroidSdk 'D:\dev\android-sdk'
```

O script verifica as dependências com `dependencies.json`, usa WiX para empacotar o MSI e gera os instaladores em `dist`. Para distribuições futuras, mantenha a chave original e a senha em armazenamento protegido com backup seguro. Configure `TECLADOWIFI_RELEASE_KEYSTORE` e `TECLADOWIFI_RELEASE_PASSWORD_FILE` com os caminhos dos arquivos. A cópia local da 0.1 em `.build` ainda é aceita neste ambiente. O build de distribuição falha se não puder usar e verificar o certificado original. Para um APK de teste, use `-Target Android -SigningMode Development`.

## Documentação

- [Arquitetura, protocolo, testes e Graphify](docs/arquitetura.md)
- [Protocolo de pareamento e compatibilidade](docs/protocolo.md)
- [Modelo de ameaças e controles da versão](docs/modelo-ameacas.md)
- [Atualização offline e geração de pacotes](docs/atualizacoes.md)
- [Design e navegação do PocketKey](docs/design/pocketkey.md)
- [Plano de evolução](docs/superpowers/plans/2026-12-05-evolucao-teclado-wifi.md)

## Próxima etapa

Validar a atualização pelo menu em aparelhos físicos e acompanhar novas versões no GitHub Releases. [Checklist de publicação](docs/atualizacoes.md#preparar-a-publicação-no-github)
