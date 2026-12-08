# Política de segurança

**Português** | [English](SECURITY.en.md)

O PocketKey envia teclas para a janela ativa do Windows. Uma falha nele pode permitir que alguém digite no PC de outra pessoa, por isso relatos de segurança são tratados com prioridade.

## Versões atendidas

| Versão | Recebe correções |
| --- | --- |
| 0.8.x | Sim |
| Anteriores à 0.8 | Não. Atualize pelo menu **Atualizações** |

## Como relatar

Não abra uma issue pública. Use o [relato privado de vulnerabilidade](https://github.com/wasdtech/PocketKey/security/advisories/new) do GitHub, que só os mantenedores veem.

Inclua, se possível:

- as versões do PocketKey no Windows e no Android;
- os passos para reproduzir e o que um atacante consegue fazer;
- se o atacante precisa estar na mesma rede, ver o QR ou ter acesso físico a um dos aparelhos.

O relato recebe uma resposta assim que possível. Depois da correção, a versão nova é publicada nos [Releases](https://github.com/wasdtech/PocketKey/releases) e o aviso de segurança é divulgado com o crédito a quem relatou, se a pessoa quiser.

## O que interessa mais

- Digitar no PC sem concluir o pareamento ou depois de o celular ser removido.
- Ler ou alterar o texto em trânsito na rede local.
- Reaproveitar um QR vencido, cancelado ou já usado.
- Fazer o app instalar um pacote de atualização que não foi assinado pelo projeto.

## Limitações conhecidas

Estes pontos estão documentados no [modelo de ameaças](docs/modelo-ameacas.md) e não precisam ser relatados:

- O instalador do Windows não tem assinatura Authenticode. Os pacotes `.twupdate` são assinados e verificados pelo app.
- O texto chega à janela que estiver ativa no PC no momento do envio.
- Quem vê o QR na tela pode iniciar um pareamento, que ainda depende da confirmação do código no PC.
