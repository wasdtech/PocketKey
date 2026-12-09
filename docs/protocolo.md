# Protocolo de pareamento do PocketKey

## Sessão `twifi2` desde a versão 0.3

O Windows escuta em um único endereço IPv4 local na porta 39483. O botão **Gerar QR code** cria um convite aleatório de 32 bytes, válido por cinco minutos. O QR contém `twifi2|endereço|39483|convite-base64|sha256-do-certificado-base64`. Um novo QR cancela o anterior.

O Android confirma a impressão digital e a validade do certificado durante TLS. Depois do TLS, envia uma das mensagens abaixo:

| Modo | Bytes enviados após o TLS | Efeito |
| --- | --- | --- |
| `1` Parear | Convite de 32 bytes, seguido de uma credencial aleatória nova de 32 bytes | O Windows confere a vigência do convite e pede aprovação local. Android e Windows mostram um código visual de quatro dígitos derivado dos dois primeiros bytes do SHA-256 da credencial, lidos em ordem de rede e reduzidos módulo 10.000. O código serve para conferir o aparelho diante do usuário. |
| `2` Reconectar | Credencial de 32 bytes | O Windows compara o SHA-256 recebido com o verificador salvo para o celular autorizado. |

O Windows devolve `1` ao aceitar e `0` ao recusar. A aprovação tem prazo de 25 segundos, com a contagem visível nos dois apps. Desde a 0.9.1 cada conexão negocia em paralelo, com até quatro negociações ao mesmo tempo e prazo de 3 segundos, então um socket parado não atrasa o celular. Uma nova sessão autenticada com a credencial salva encerra a anterior, que é o mesmo celular voltando depois de trocar de rede ou reabrir o app. Só uma confirmação de pareamento fica aberta por vez. O convite é consumido após aprovação, antes de salvar o novo verificador. O Windows guarda um celular. Ao confirmar outro, substitui a autorização anterior. Se o Android perder a confirmação, o usuário pode gerar outro QR. O Windows pode revogar a autorização a qualquer momento e o Android pode esquecer o PC localmente.

A identidade do PC é independente do convite. O Windows guarda o certificado e o verificador com DPAPI no perfil do usuário. O Android guarda endereço, impressão digital e credencial em arquivo cifrado por chave mantida no Android Keystore. Se o IP mudar, o pareamento por QR atualiza o endereço. Se o certificado mudar, a tentativa existente é recusada e um pareamento novo restabelece a confiança.

Pausar, bloquear a sessão do Windows, trocar de interface ou remover o celular fecha o receptor em uso e cancela o convite. O desbloqueio mantém a pausa até o usuário retomar. Uma sessão rejeitada termina antes de ler qualquer mensagem de teclado.

## Mensagens de digitação

Depois do aceite, o formato da 0.2 continua igual: tipo em um byte, tamanho em dois bytes e conteúdo opcional de até 16.384 bytes. `0` é texto UTF-8, `1` é Enter, `2` é Backspace e `3` é sinal de atividade. As três últimas ações têm conteúdo de comprimento zero. A resposta por mensagem vale `1` quando aceita e `0` quando a entrada é recusada. Desde a 0.9.1 o Windows responde `2` quando a janela em foco roda como administrador: o Windows descarta em silêncio a digitação simulada para ela, então o receptor confere antes e avisa. Com o Windows bloqueado, o receptor continua aceitando a conexão, mas responde `3` e não digita, porque o Windows não aceita digitação simulada na tela de bloqueio; o Android mostra que o PC está bloqueado e volta a digitar sozinho depois do desbloqueio. Clientes anteriores tratam `2` e `3` como recusa. O Android 0.9.1 mantém a sessão depois de `0` ou `2` e mostra o motivo; só uma falha de rede encerra a sessão. O receptor mantém os prazos de leitura da 0.2. Não há reenvio automático após falha.

## Atalhos básicos desde a 0.4

A versão 0.4 mantém o QR `twifi2` e as credenciais existentes. Depois de confirmar a identidade TLS e antes de transmitir a credencial, o Android testa o byte `0`. Um receptor 0.4 responde `2` e recebe o modo de autenticação normal (parear `1` ou reconectar `2`) na mesma conexão. Um receptor 0.3 responde `0` e fecha. Somente nesse caso o Android abre outro canal TLS para o mesmo certificado e segue a autenticação original sem o menu **Teclas do PC**. Um erro ou recusa após o envio da credencial não aciona uma tentativa de compatibilidade.

Com a extensão negociada e a sessão autenticada, o tipo `4` aceita um nome de tecla ASCII de até 16 bytes. A lista dos dois apps é `TAB`, `SHIFT_TAB`, `ESC`, `LEFT`, `RIGHT`, `UP`, `DOWN`, `HOME`, `END`, `DELETE`, `CTRL_A`, `CTRL_C`, `CTRL_V` e `CTRL_Z`. O Windows encerra a conexão para um identificador desconhecido. Uma sequência de teclas de atalho é enviada em lote, com tentativa de liberar teclas que ficaram pressionadas após resposta parcial de `SendInput`.

O editor de revisão envia um único frame de texto (`0`) somente após **Enviar ao PC**, limitado a 4.096 bytes UTF-8 no Android. Quebras CRLF e CR são normalizadas para LF. Em sucesso confirmado, o Android limpa o rascunho. Em entrega incerta ou recusada, apresenta o estado e preserva o rascunho, com reenvio somente por ação do usuário.

## Recortar e refazer na 0.7.2

Depois da resposta `2` à consulta inicial de atalhos, o Android 0.7.2 envia o byte `3` para consultar o suporte a edição. Essa troca ocorre no canal TLS, antes do envio do convite ou da credencial.

| Resposta do Windows | Próxima ação do Android 0.7.2 |
| --- | --- |
| `3` | Continua no mesmo canal, envia o modo de autenticação e, após o aceite, oferece **Recortar** (`CTRL_X`) e **Refazer** (`CTRL_Y`) no painel. Ambos usam mensagens do tipo `4`. |
| `0` após a consulta de edição | Abre outro canal TLS, verifica de novo o certificado, repete a consulta básica e exige a resposta `2` antes de autenticar. O painel oferece os atalhos básicos. |
| Outra resposta à consulta de edição | Encerra a tentativa por incompatibilidade. |

Clientes anteriores podem enviar o modo de autenticação logo depois da resposta `2`. O receptor 0.7.2 aceita essa sequência. A consulta de edição informa ao Android quais botões exibir. O Windows valida cada nome recebido contra a sua lista de atalhos após autenticar a sessão.

## Compatibilidade de atualização

Desde a 0.8.3 o Android recusa QR `twifi1`, que abria sessão sem credencial nem código de confirmação, e aceita apenas endereços de rede local (10/8, 172.16/12, 192.168/16 e 100.64/10). Um QR com o mesmo certificado e outro endereço atualiza o PC salvo; um QR de outro PC pede confirmação antes de substituí-lo. O Windows emite apenas `twifi2` desde a 0.3, com confirmação local para o primeiro pareamento. Para atualizar primeiro o Windows, em seguida atualize o Android para voltar a se conectar.
