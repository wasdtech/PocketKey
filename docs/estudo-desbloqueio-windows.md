# Estudo: desbloquear o Windows pelo celular

Estado: pesquisa, nada implementado. Data: dezembro de 2026.

## Por que o PocketKey de hoje não funciona na tela de bloqueio

A tela de bloqueio roda numa área separada do Windows, e um app comum não consegue digitar nela. A única forma suportada de entrar nessa tela é um provedor de credenciais: uma DLL COM nativa que o LogonUI carrega e que roda como SYSTEM. Para desbloquear, ele monta uma estrutura `KERB_INTERACTIVE_UNLOCK_LOGON` com o usuário e a **senha real** da conta e a entrega ao Windows ([cenários do provedor](https://learn.microsoft.com/en-us/windows/win32/api/credentialprovider/ne-credentialprovider-credential_provider_usage_scenario), [provedores no Windows](https://learn.microsoft.com/en-us/windows/win32/secauthn/credential-providers-in-windows)). Qualquer solução precisa, portanto, guardar a senha do Windows em algum lugar.

## O que já existe e por que não serve direto

| Opção | Situação | Conclusão |
|---|---|---|
| Windows Hello companion device framework (a API oficial para desbloqueio por outro aparelho) | Só funciona para desenvolvedores que a Microsoft habilita, e partes dela estão marcadas como obsoletas ([documentação](https://learn.microsoft.com/en-us/uwp/api/windows.security.authentication.identity.provider.secondaryauthenticationfactorinfo)) | Inviável para um projeto independente |
| Multi-factor unlock / Trusted Signal | Proximidade do celular só vale como segundo fator, em Windows Hello for Business ([documentação](https://learn.microsoft.com/en-us/windows/security/identity-protection/hello-for-business/multifactor-unlock)) | Empresarial, não abre o PC sozinho |
| Bloqueio dinâmico | Só **bloqueia** quando o celular se afasta ([documentação](https://learn.microsoft.com/en-us/windows/security/identity-protection/hello-for-business/hello-feature-dynamic-lock)) | Não desbloqueia |
| Passkey no celular (FIDO2 por QR) | Na tela de login, só para contas Microsoft Entra (empresa) ([anúncio](https://techcommunity.microsoft.com/blog/windows-itpro-blog/expand-passwordless-access-with-confidence/4572666), [passkeys no Windows](https://learn.microsoft.com/en-us/windows/security/identity-protection/passkeys)) | Não atende conta local nem conta Microsoft pessoal |
| Projetos abertos (ex.: [hodor](https://github.com/PsyChip/hodor)) | Qualquer programa que escreva no pipe desbloqueia; a senha trafega em texto; basta o celular estar perto | Mostra a mecânica, mas é o modelo a evitar |
| Duo for Windows Logon | Aprovação por push com servidor na nuvem; offline usa código de uso único. Já teve código offline reutilizável (CVE-2023-20123) ([docs](https://duo.com/docs/rdp), [offline](https://duo.com/blog/building-windows-offline)) | Boa referência de "falhar fechado" e de limitar o modo offline |

## Lições de segurança da pesquisa

1. **Proximidade não é intenção.** Desbloqueio por Bluetooth já foi burlado por amplificação de sinal e falsificação do aparelho no Windows ([BlueMaster, Black Hat EU 2019](https://research.samsung.com/research-papers/BlueMaster-Bypassing-and-Fixing-Bluetooth-based-Proximity-Authentication)), e relays analógicos abriram fechaduras a 65 m ([arXiv 2202.06554](https://arxiv.org/abs/2202.06554)). Cada desbloqueio precisa de um toque e da biometria no celular, nunca de "estar perto".
2. **Nenhum dos lados deve guardar a senha sozinho.** O desbloqueio do Mac pelo Apple Watch faz assim: o Mac guarda um registro cifrado, o relógio guarda o segredo que o abre, as chaves são combinadas no pareamento e o segredo é trocado a cada desbloqueio. Além disso, o Mac precisa ter sido desbloqueado normalmente uma vez depois que o relógio foi colocado no pulso ([Apple Platform Security](https://support.apple.com/guide/security/automatically-unlock-apple-devices-sec6ab47ebfc/web)).
3. **A chave do celular precisa exigir biometria no hardware.** No Android: chave no Keystore com `setUserAuthenticationRequired`, uso por meio do `CryptoObject` do BiometricPrompt (sem ele, a biometria pode ser contornada), StrongBox quando houver e conferência com `isUserAuthenticationRequirementEnforcedBySecureHardware` ([Keystore](https://developer.android.com/privacy-and-security/keystore), [autenticação no Android](https://source.android.com/docs/security/features/authentication)).
4. **No PC, o registro cifrado não pode valer fora daquela máquina.** Usar TPM (Microsoft Platform Crypto Provider) ou DPAPI no escopo da máquina, nunca texto puro ([guia de senhas da Microsoft](https://learn.microsoft.com/en-us/windows/win32/secbp/handling-passwords)).
5. **Contas sem senha.** Se a conta Microsoft estiver com "Exigir Windows Hello" ligado, a senha pode nem aparecer como opção, e o recurso não funcionaria nessas contas.

## Desenho proposto, se um dia for feito

Componentes:
- **Provedor de credenciais** (DLL C++ pequena, instalador separado com administrador, desligado por padrão).
- **PocketKey Windows**, que faz o cadastro.
- **PocketKey Android**, que aprova.

Cadastro (com o PC desbloqueado):
1. O usuário liga "Desbloquear este PC pelo celular" no Windows e digita a senha do Windows uma vez.
2. O PC gera um segredo aleatório S, cifra a senha com S e guarda o resultado protegido pelo TPM. A senha em texto e S são apagados do PC.
3. S vai para o celular pelo canal TLS já pareado e é guardado cifrado com uma chave do Keystore que exige biometria a cada uso e é invalidada se uma nova digital for cadastrada.

Desbloqueio:
1. Na tela de bloqueio, o provedor mostra "Desbloquear com PocketKey" e abre uma conexão para o celular já pareado (mesma impressão digital TLS, mesma credencial).
2. O celular mostra "Desbloquear PC-do-João?" e pede a biometria. Só com a digital S é decifrado e enviado.
3. O provedor abre a senha, entrega ao Windows e logo depois troca S (novo segredo, novo registro cifrado), como o Apple Watch faz.

Regras:
- Só desbloqueia uma sessão já aberta; **depois de reiniciar o PC, o primeiro login é sempre com a senha** (como o Apple Watch).
- Prazo: só vale até N horas depois do bloqueio (ex.: 8 h).
- Três falhas seguidas desligam o recurso até o próximo login com senha. Falhar fechado em qualquer erro.
- Troca de senha do Windows: o desbloqueio falha, o registro é apagado e o celular pede novo cadastro.
- Revogar a qualquer momento nos dois lados; desinstalar remove a DLL e o registro.
- Registrar cada desbloqueio no log de eventos do Windows e no histórico do celular, e mostrar "Desbloqueado pelo celular às 14:32" depois de entrar.

O que esse desenho protege:
- **Celular roubado:** sem a biometria, S não sai do Keystore; e ainda precisaria estar na mesma rede do PC.
- **Disco do PC copiado:** o registro só abre com o TPM daquele PC e com S.
- **Alguém na rede:** TLS com certificado fixo e credencial do celular, como hoje.
- **Relay de proximidade:** não existe gatilho por proximidade.

Riscos que sobram:
- A DLL roda como SYSTEM no LogonUI. Um defeito pode travar a tela de login, então o código tem que ser mínimo, muito testado e cair para os outros provedores em caso de erro.
- Antivírus e Smart App Control podem estranhar uma DLL de login sem assinatura de código.
- Trabalho grande: C++ COM nativo, instalador com administrador, teste em máquina virtual.
- Muda o modelo de ameaças do projeto (`docs/modelo-ameacas.md`): o PocketKey passa a ser uma forma de entrar no PC.

## Alternativas menores

1. **Aviso claro de PC bloqueado e retomada sozinha** (proposto antes): o celular mostra "O PC está bloqueado" em vez de um erro, e volta a digitar ao desbloquear. Risco quase zero.
2. **Não deixar o PC bloquear por inatividade enquanto o celular está digitando:** pedir ao Windows que mantenha a tela ligada (`SetThreadExecutionState` com `ES_DISPLAY_REQUIRED`) só enquanto houver sessão ativa e digitação recente. Resolve o caso mais comum, em que o PC bloqueia sozinho no meio do uso. O bloqueio manual (Win+L) continua funcionando.
3. **Desbloqueio completo** com o desenho acima, como recurso opcional e separado.

Recomendação: fazer 1 e 2 agora, e tratar 3 como projeto próprio, só se o uso real mostrar que vale o risco.
