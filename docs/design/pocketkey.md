# PocketKey · Interface e navegação

[Conceito do Android e Windows](pocketkey-conceito-v1.png) · [Conceito dos submenus e do pareamento](pocketkey-menus-pareamento-v1.png). As duas imagens foram geradas com o ImageGen integrado do GPT.

O PocketKey usa fundo grafite azulado, superfícies mais claras e verde-menta nas ações principais. No Windows, a conexão e o QR ficam lado a lado com espaço disponível e passam para uma coluna em janelas estreitas. No Android, a tela inicial destaca o PC salvo e a tela conectada deixa **Ao vivo** e **Revisar** sempre identificáveis.

## Mapa dos submenus

| Entrada | O que aparece | O que acontece ao sair |
| --- | --- | --- |
| Android · **Meu PC** (toque no cartão do PC) | Endereço salvo e **Esquecer PC**, com confirmação antes de apagar o pareamento do celular | **Voltar** mantém o PC salvo |
| Android · **Teclas do PC** | **Navegação** reúne as setas, Home, End, Tab, Shift+Tab e Esc. **Edição** inclui copiar, colar, desfazer, Delete e selecionar tudo. Recortar e refazer aparecem quando o PC anuncia suporte | Setas, Home, End, Tab, Shift+Tab e Delete mantêm o painel aberto para toques repetidos. As demais teclas enviam o comando e fecham o painel. **Voltar** ou **×** fecha o painel e retorna ao editor |
| Android · **Colar código** | Campo do código `twifi2\|…`, **Colar da área de transferência** e **Conectar com este código** | **Cancelar** ou Voltar retorna à tela inicial |
| Android · **Atualizações** | Importação de pacote assinado por arquivo | **Voltar** retorna à tela inicial |
| Android · **Idioma (Language)** | Lista dos onze idiomas, cada um escrito na própria língua, com o atual marcado | Ao escolher, o app salva a opção e redesenha a tela. **Cancelar** mantém o idioma atual |
| Windows · **Celular** | **Gerar QR code**, **Cancelar convite** e **Remover celular**. Cancelar invalida o convite ativo. Remover revoga o celular autorizado após confirmação | Fechar o menu conserva a sessão |
| Windows · **Atualizações** | **Importar arquivo**, número da versão instalada e o submenu **Idioma (Language)**, que também está no menu da bandeja | Ao importar, o PocketKey pede para pausar antes de abrir o seletor. A escolha de idioma redesenha a janela na hora, sem interromper a sessão |

## Confirmação de pareamento

Quando o Android abre um convite novo, ele exibe **Aguardando confirmação**, o código de quatro dígitos e três pontos animados. No Windows, a solicitação abre o painel **Confirmar código** e **Recusar**, com o mesmo número em destaque. A animação acompanha apenas a espera. Ela termina quando a solicitação é aprovada, recusada, cancelada ou expira. O Windows mantém o limite de 25 segundos para aprovar a solicitação recebida. O convite QR continua válido por até cinco minutos enquanto estiver disponível.

O código exibido é lido pelo leitor de tela como quatro dígitos. A animação segue a configuração do sistema. O Windows exibe pontos estáticos também em alto contraste. O endereço, teclado e QR desenhados nas referências servem para ilustrar os estados do app.

## Marca e compatibilidade

PocketKey aparece no lançador Android, no menu Iniciar, na bandeja, no MSI e nos instaladores desta versão. O Android usa o mesmo identificador e certificado. O Windows usa o mesmo código de atualização MSI, o executável interno e o perfil local já existentes. O protocolo de pareamento e a chave pública dos pacotes de atualização continuam reconhecíveis pelas versões anteriores.

## Prompts utilizados

**Renomeação do conceito**

```text
Edit this existing product interface concept board for a rebrand. Change only the three primary app name wordmarks, one on each Android mockup and one in the Windows title bar, from “Teclado Wi-Fi” to the exact new name “PocketKey” with capital P and K. Preserve the layout, overall composition, exact sizing, colors, typography styling, the keyboard-line emblem and other icons, QR placeholder layout, and all other UI copy in Brazilian Portuguese as closely as possible. Maintain clarity and a crisp native dark graphite and mint appearance. All three app names must read exactly PocketKey. Keep this in the same landscape size and ratio. Do not add additional brand captions, marketing copy, or features.
```

**Submenus e confirmação**

```text
Design a follow-up high-fidelity interface board for PocketKey, a Portuguese Android-to-Windows keyboard app. Match the attached original PocketKey design, charcoal navy #111A22, slate panels, mint #91F1CD, warm white typography, line keyboard icon, restrained rounded controls, crisp native utility feel. Landscape board of three large, readable, adjacent flat views, without photographic devices, logos, outer headings or marketing. Left view: Android connected live keyboard with an open “Teclas do PC” bottom sheet, showing two clear grouped menu rows “Navegação” and “Edição”, simple keyboard-navigation glyphs, and “Voltar”. Context small labels “Ao vivo” and “Conectado ao PC”. Middle view: Android waiting to pair, app bar “PocketKey”, anchor headline “Aguardando confirmação”, a small temporary visual linking icon or three consecutive mint progress dots, large four digit code “4821”, instruction “Confirme este código no Windows.” and a visible “Cancelar” button. Right view: a wider Windows PocketKey window, showing a side panel explicitly waiting for local confirmation, headline “Confirme o pareamento”, large matching number “4821”, three discreet progress marks, the instruction “Compare com o código no celular.”, a mint “Confirmar código” button and an outlined “Recusar” button. Lower edge shows restrained Windows menu triggers “Celular” and “Atualizações”, no menus open in this waiting state. Make the confirmation number the focal point on both platforms, visible and easy to compare. Use only these labels, Brazilian Portuguese, moderate detail and a calm slate background. The animation is represented by three static progress dots; it will be implemented in native UI separately.
```


## Comportamentos da interface

- **Primeiro uso no Android.** Sem PC salvo, a tela inicial mostra o cartão **Como conectar** com três passos numerados, e **Escanear QR code** vira a ação principal.
- **Visor do QR.** A câmera aparece em um painel arredondado, sem distorção, com a área do QR marcada em menta e as bordas escurecidas.
- **Saída rápida do app.** O Android mantém a sessão por 30 segundos fora da tela, o suficiente para conferir uma mensagem ou trocar de app. Depois disso desconecta e avisa na tela inicial. Voltar na tela do teclado leva o app para segundo plano, sem encerrar a sessão de imediato.
- **Validade do convite no Windows.** Abaixo do QR, **Vence em m:ss** conta o tempo restante. Nos últimos 30 segundos a contagem muda para âmbar.
- **Bandeja do Windows.** Um clique abre a janela. O menu oferece **Pausar/Retomar**, **Remover celular**, **Idioma (Language)** e **Sair**, e a dica da bandeja mostra o estado atual. Os menus seguem o tema escuro, exceto em alto contraste.
- **Foco por teclado no Windows.** O anel de foco menta aparece só ao navegar pelo teclado. Na confirmação, o foco inicial fica em **Recusar** para evitar aprovar com Enter por engano.
- **Idiomas.** Os textos ficam em tabelas por idioma, em `windows/Strings.cs` e `android/.../Strings.java`. O português é o texto de referência, e `tests/Test-Strings.ps1` confere se cada idioma tem as mesmas chaves e marcadores. O rótulo do seletor sempre traz "(Language)" para quem abriu o app numa língua que não lê. Em árabe, as duas plataformas espelham o layout, os ícones direcionais e os menus, mas mantêm da esquerda para a direita o código do convite, o código de confirmação e o endereço. No Windows, a fonte de um botão encolhe até 72% quando o texto não cabe, e os títulos encolhem do mesmo jeito. No Android, os textos quebram linha, e o layout continua usável com a fonte do sistema em 2x.
- **Mensagens de problema.** Falhas de conexão, de câmera ou do pareamento salvo aparecem em tom de alerta na tela inicial, sempre com o texto explicando o que aconteceu.

## Telas verificadas

| Fluxo | Captura |
| --- | --- |
| Android sem PC salvo | [Primeiro uso](android-primeiro-uso.png) |
| Android com PC salvo | [Início](android-inicio.png) |
| Detalhes do PC salvo | [Meu PC](android-meu-pc.png) |
| Leitura do QR | [Escanear](android-escanear.png) |
| Código copiado do PC | [Colar código](android-colar-codigo.png) |
| QR de outro PC | [Trocar o PC salvo?](android-trocar-pc.png) |
| QR fora da rede local | [Endereço recusado](android-endereco-externo.png) |
| Aprovação no Android | [Aguardando confirmação](android-confirmacao.png) |
| Digitação ao vivo | [Teclado](android-teclado.png) |
| Navegação e edição | [Teclas do PC](android-atalhos.png) · [com fonte 2×](android-atalhos-fonte-2x.png) |
| Windows com convite de demonstração | [Conexão](windows-conexao.png) |
| Aprovação no Windows | [Confirmação](windows-confirmacao.png) |

As capturas do Android foram feitas no emulador API 36, durante um pareamento com um receptor de teste local, com o build da 0.8.1. A câmera do emulador mostra uma cena sintética. Com a fonte do sistema em 2×, as telas inicial, do teclado e de Teclas do PC continuam legíveis. Todos os controles têm rótulo para o TalkBack e área de toque de pelo menos 48 dp. As capturas do Windows foram renderizadas em 100% de escala com dados de demonstração. Os testes em 125% e 150% de escala, com TalkBack em aparelho físico e com Narrador ainda precisam ser feitos manualmente.
