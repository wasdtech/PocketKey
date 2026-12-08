# Modelo de ameaças do PocketKey

## Ativos e fronteiras

O app transporta texto e ações de teclado de um celular para a janela ativa do usuário no Windows. As fronteiras são o QR visível na tela, a rede local, a sessão Windows e os arquivos do build. Os ativos são a identidade do PC, o convite, a disponibilidade do receptor, a privacidade do texto e a continuidade da assinatura do APK.

## Controles na 0.7.2

| Situação | Controle atual |
| --- | --- |
| Outro dispositivo chega ao receptor | TLS, verificação do certificado no Android, token de 32 bytes e autenticação anterior à entrada de teclas |
| Convite é reutilizado ou compartilhado | QR emitido por ação local, validade de cinco minutos, consumo único e confirmação do mesmo código nos dois aparelhos. A alternativa sem câmera usa o mesmo convite completo e o mesmo fluxo TLS |
| Um celular aprovado é perdido | Windows guarda o verificador da credencial e pode revogá-la. O Android protege a credencial com Keystore e mantém o arquivo fora do backup |
| O Windows fica bloqueado | O receptor impede digitação ao detectar o bloqueio e fecha a conexão. Após desbloquear, o usuário retoma manualmente |
| O Android sai da tela com a sessão aberta | A conexão fica aberta por até 30 segundos fora da tela e depois é encerrada. Nesse intervalo nada é enviado sem toque no app, e pausar no Windows ou bloquear o PC continua fechando a sessão na hora |
| Sessão ou mensagem fica incompleta | Prazo total para autenticação e leitura de frame, validação de tipo e tamanho, UTF-8 estrito e encerramento de conexão inativa |
| Rede cai no meio de uma edição | Fila limitada por conexão, pausa com aviso para o usuário verificar o campo no PC e começo da sessão seguinte sem reenvio |
| Um comando fora da interface chega ao receptor | Depois da autenticação e da negociação de atalhos, o Windows confere cada nome na lista de Keyboard.cs. A 0.7.2 inclui CTRL_X e CTRL_Y e encerra a conexão ao receber um nome desconhecido |
| O envio de um rascunho fica incerto | Conteúdo mantido em memória e reenvio permitido por novo toque. A resposta de uma sessão encerrada não limpa o rascunho |
| Arquivo recebido durante o build muda | Versões e SHA‑256 em `dependencies.json`, verificação do download e do cache antes do uso |
| APK de distribuição assinado com outra chave | Verificação do certificado esperado antes de copiar para `dist`; chaves de teste produzem um APK identificado como desenvolvimento |
| Instalação Windows falha durante a troca | Windows Installer gerencia a transação do MSI, as atualizações registradas e a remoção. O estado de pareamento fica fora da pasta dos executáveis |
| O pacote importado foi alterado, pertence a outro app ou é antigo | O verificador confere assinatura RSA-3072/SHA-256, plataforma, produto, versão, limites e SHA-256 do instalador. Antes de abrir a instalação, o Android confere a identidade e o certificado do APK e o Windows confere `UpgradeCode` e `ProductVersion` do MSI |
| A sessão de digitação continua durante a atualização | No Windows, a importação pausa o teclado antes de abrir o seletor. A instalação é entregue ao sistema depois da confirmação do usuário |
| A chave que assina atualizações vaza na publicação | O certificado público acompanha o código e a chave privada permanece protegida por DPAPI no perfil de assinatura, fora do Git e dos artefatos publicados |

## Riscos residuais e próximos controles

- Compartilhe o QR apenas com quem deve controlar o PC. Confirme o pareamento depois de comparar o número visível no Android. O Android recusa QR de endereços fora da rede local e pergunta antes de trocar o PC salvo por outro.
- A entrada chega à janela que estiver ativa no PC no momento do envio. Prefira selecionar o destino no Windows antes de começar e pausar a sessão ao trocar de contexto.
- Os instaladores Windows 0.7.2 são distribuídos sem Authenticode. A assinatura do `.twupdate` é conferida dentro do app. Os hashes dos arquivos de distribuição ficam em `dist/SHA256SUMS.txt`.
- Antes de habilitar a consulta online, definir a origem HTTPS dos releases, a recuperação e rotação da chave e os testes do fluxo de download. [Checklist de publicação](atualizacoes.md#preparar-a-publicação-no-github)

Os cenários, critérios e fontes adicionais estão na [seção de cibersegurança do plano](superpowers/plans/2026-12-05-evolucao-teclado-wifi.md#cibersegurança-e-privacidade).

Na consulta ao OSV de 5 de dezembro de 2026, a busca por QRCoder 1.6.0 em NuGet e `com.google.zxing:core` 3.5.3 em Maven retornou sem avisos para as duas versões. Esse resultado descreve a base consultada naquele momento. O [inventário da versão atual](../dist/PocketKey-All-Release.cdx.json) registra as versões e hashes usados no build.
