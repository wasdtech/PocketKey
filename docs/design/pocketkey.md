# PocketKey · Interface e navegação

[Conceito do Android e Windows](pocketkey-conceito-v1.png) · [Conceito dos submenus e do pareamento](pocketkey-menus-pareamento-v1.png). As duas imagens foram geradas com o ImageGen integrado do GPT.

O PocketKey usa fundo grafite azulado, superfícies mais claras e verde-menta nas ações principais. No Windows, a conexão e o QR ficam lado a lado com espaço disponível e passam para uma coluna em janelas estreitas. No Android, a tela inicial destaca o PC salvo e a tela conectada deixa **Ao vivo** e **Revisar** sempre identificáveis.

## Mapa dos submenus

| Entrada | O que aparece | O que acontece ao sair |
| --- | --- | --- |
| Android · **Meu PC** | Endereço salvo e **Esquecer PC**, com confirmação antes de apagar o pareamento do celular | **Voltar** mantém o PC salvo |
| Android · **Teclas do PC** | **Navegação** reúne as setas, Home, End, Tab, Shift+Tab e Esc. **Edição** inclui copiar, colar, desfazer, Delete e selecionar tudo. Recortar e refazer aparecem quando o PC anuncia suporte | Tocar em uma tecla fecha o painel e envia o comando. **Voltar** ou **×** fecha o painel e retorna ao editor |
| Android · **Atualizações** | Importação de pacote assinado por arquivo | **Voltar** retorna à tela inicial |
| Windows · **Celular** | **Gerar QR code**, **Cancelar QR** e **Remover celular**. Cancelar invalida o convite ativo. Remover revoga o celular autorizado após confirmação | Fechar o menu conserva a sessão |
| Windows · **Atualizações** | **Importar arquivo** e número da versão instalada | Ao importar, o receptor pede para pausar antes de abrir o seletor |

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


## Comparação visual da versão 0.7.1

O Windows concentra a confirmação em uma tela com o código centralizado e duas ações. As capturas da [conexão](windows-conexao-0.7.1.png) e da [confirmação](windows-confirmacao-0.7.1.png) mostram o aplicativo renderizado com dados de demonstração. A barra de título depende da composição do Windows.

No Android, o cartão do PC usa o ícone de monitor, o campo de digitação reúne rótulo e texto, e a tela de confirmação mostra os dois dispositivos ligados pelos pontos animados. Cancelar fica no rodapé quando há espaço. A comparação visual em aparelho físico está pendente.

## Telas verificadas na 0.7.2

| Fluxo | Captura da versão distribuída |
| --- | --- |
| Android com PC salvo | [Início](android-inicio-0.7.2.png) |
| Digitação ao vivo e teclado do sistema | [Teclado](android-teclado-0.7.2.png) |
| Navegação e edição | [Teclas do PC](android-atalhos-0.7.2.png) |
| Aprovação no Android | [Aguardando confirmação](android-confirmacao-0.7.2.png) |
| Windows com convite de demonstração | [Conexão](windows-conexao-0.7.2.png) |
| Aprovação no Windows | [Confirmação](windows-confirmacao-0.7.2.png) |

As capturas do Android foram feitas no emulador API 36 com o APK assinado, durante um pareamento com um receptor de teste. O teclado de letras segue o tema do IME escolhido no aparelho. No Windows, o menu Celular reúne gerar e cancelar QR e remover o celular. Esc também cancela o convite. Os ícones dos controles usam os recursos nativos de cada plataforma. Recortar e Refazer aparecem quando o receptor confirma suporte aos dois comandos.
