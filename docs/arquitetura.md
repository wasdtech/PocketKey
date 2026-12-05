# Arquitetura e manutenção do PocketKey

## Fluxo principal

PocketKey é a marca de interface e distribuição desde a 0.7. As especificações da [interface e navegação](design/pocketkey.md) descrevem os submenus e o pareamento animado. O identificador Android, a identidade de atualização MSI e os caminhos do pareamento continuam compatíveis com a 0.6.1.

```mermaid
flowchart LR
    QR[QR exibido no Windows] --> Scan[Leitura no Android]
    Scan --> C[Connection verifica o certificado e envia a credencial]
    Saved[PC lembrado no Android] --> C
    Editor[Teclado e editor Android] --> C
    C -->|TLS na rede local| R[Receiver autentica e valida mensagens]
    R --> P[Aprovação local e PairingStore]
    R --> K[Keyboard chama SendInput]
    K --> W[Janela ativa do Windows]
    R -->|Confirmação| C
```

| Componente | Responsabilidade |
| --- | --- |
| `android/src/br/com/tecladowifi/MainActivity.java` | Interface, câmera, digitação ao vivo, ciclo de vida e entrega dos comandos em ordem |
| `PocketStyle.java`, `PairingPulse.java` e `android/res/drawable/` | Estilo dos controles Android, animação de espera e ícones. O teclado de letras e seu tema vêm do método de entrada escolhido no aparelho |
| `android/src/br/com/tecladowifi/RemoteKey.java` | Nomes de atalhos enviados ao PC e rótulos usados para acessibilidade no painel |
| `android/src/br/com/tecladowifi/Connection.java` | Validação do QR, TLS, token, fila de edições por conexão e codificação das mensagens |
| `android/src/br/com/tecladowifi/TrustedPcStore.java` | Armazenamento do PC autorizado protegido pelo Android Keystore |
| `android/src/br/com/tecladowifi/QrFrameDecoder.java` | Leitura do centro e do quadro completo com ZXing. A câmera entrega um quadro por vez para análise em segundo plano |
| `android/src/br/com/tecladowifi/OfflineUpdate.java` e `UpdateActivity.java` | Verificação da atualização local e confirmação pelo instalador Android |
| `android/src/br/com/tecladowifi/ReviewDraft.java` e `LiveTextEdit.java` | Ciclo de envio explícito do rascunho e cálculo de alterações no modo ao vivo |
| `windows/App.cs` | Rede, QR, autorização local, bandeja e pausa ao bloquear |
| `windows/Receiver.cs` | Canal TLS, autenticação, prazos de leitura, validação e encaminhamento das mensagens |
| `windows/PairingStore.cs` | Identidade TLS, endereço preferido e verificador de credencial protegidos por DPAPI |
| `windows/OfflineUpdate.cs` e `WindowsUpdate.cs` | Verificação do pacote local, identificação do MSI e abertura do Windows Installer |
| `windows/Keyboard.cs` | Conversão de texto e teclas em eventos de entrada do Windows |
| `windows/Installer.wxs` e `windows/Setup.cs` | MSI por usuário, atualização e remoção. O EXE abre o mesmo MSI pelo Windows Installer |
| `build.ps1` e `dependencies.json` | Compilação, verificação dos downloads, inventário CycloneDX em `dist` e validação da assinatura Android |

Na 0.7.2, o Android monta o painel de edição conforme a resposta do receptor. Para alterar um atalho, confira o nome em `RemoteKey.java`, a ação no painel em `MainActivity.java` e a combinação de teclas aceita por `Keyboard.cs`. A negociação entre versões está no [guia do protocolo](protocolo.md#recortar-e-refazer-na-072).

## Protocolo `twifi1` da 0.2

A versão com reconexão usa [o protocolo `twifi2`](protocolo.md), com identidade persistente, aprovação local e convite temporário. O Android ainda implementa o caminho abaixo para sessões temporárias com Windows 0.2.

O QR contém o identificador de versão, o endereço IPv4 local, a porta, um token de 32 bytes e a impressão digital SHA‑256 do certificado TLS. Impressão e token usam Base64. O Android valida o certificado apresentado e sua validade antes de enviar o token no túnel TLS. O receptor responde com um byte de aceitação ou recusa.

Cada mensagem começa com o tipo em um byte e o tamanho do conteúdo em dois bytes, em ordem de rede. O conteúdo aceita até 16.384 bytes. O receptor confirma cada mensagem válida com um byte de resultado.

| Código | Mensagem | Conteúdo |
| --- | --- | --- |
| 0 | Texto | UTF-8 |
| 1 | Enter | Vazio |
| 2 | Backspace | Vazio |
| 3 | Sinal de atividade | Vazio |

A 0.2 preserva esse formato. O Windows dá até cinco segundos para TLS e autenticação e oito segundos para receber um frame completo, incluindo o tempo ocioso. O Android envia um sinal periódico de atividade a cada dois segundos quando o worker estiver livre. Limites por edição e conexão evitam enfileiramento indefinido. Após encerramento, a próxima sessão começa sem reaproveitar a fila anterior.

O resultado do Windows informa se `SendInput` aceitou a solicitação. Uma resposta perdida deixa a entrega incerta e um aplicativo de destino pode tratar as teclas à sua maneira. A interface orienta a verificar o texto antes de reenviar.

## Graphify

Com o CLI Graphify instalado, execute na pasta `TecladoWiFi`:

```powershell
graphify extract . --code-only --max-workers 2
graphify cluster-only . --no-label
graphify explain Receiver
graphify query "Connection Receiver Keyboard" --depth 2
```

Abra [graph.html](../graphify-out/graph.html) para navegar, [GRAPH_REPORT.md](../graphify-out/GRAPH_REPORT.md) para ler o relatório e [graph.json](../graphify-out/graph.json) para consultas pelo CLI. Execute a extração e a atualização dos agrupamentos novamente após mudar o código. O modo `--code-only` usa análise local, e `--no-label` mantém os nomes automáticos dos agrupamentos. A lista `.graphifyignore` exclui a área de compilação, arquivos de distribuição e os formatos de chave usados no projeto.

O Graphify mapeia símbolos e relações extraídas da árvore de código. O tráfego TLS entre Java e C# é um contrato entre dois processos, descrito no diagrama e na tabela acima. [Documentação oficial do Graphify](https://www.graphiffy.com/docs/cli)

## Verificações locais

Execute o build antes dos testes. O teste de protocolo usa `127.0.0.1`. O teste de entrada abre uma janela própria e só envia teclas quando essa janela tem foco. O teste de instalação lê as tabelas do MSI sem modificar o perfil. Com `-AdministrativeExtract`, o Windows Installer extrai uma imagem temporária em `.build`, sem registrar o produto como instalado.

```powershell
.\tests\Test-BuildIntegrity.ps1
.\tests\Test-QrFrame.ps1
.\tests\Test-WindowsInstall.ps1
.\tests\Test-PairingStore.ps1
.\tests\Test-UpdatePackages.ps1 -Published
.\tests\Test-InputEditing.ps1
.\tests\Run-ProtocolSmoke.ps1
.\tests\Run-WindowsInputSmoke.ps1
```

Para validar uma distribuição, confira a assinatura e o número da versão do APK, atualize uma instalação Android de teste e experimente retomar o pareamento. Confira QR, código colado, TalkBack, fonte ampliada e teclado na tela. No Windows, use um perfil de teste para verificar atualização do EXE antigo para MSI, atalho único, escalas de 125% e 150% e remoção em **Aplicativos instalados**. O pacote grava em `%LOCALAPPDATA%\Programs\TecladoWiFi`. O pareamento fica separado, em `%LOCALAPPDATA%\TecladoWiFi`.
