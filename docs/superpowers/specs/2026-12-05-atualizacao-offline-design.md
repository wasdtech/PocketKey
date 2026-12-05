# Atualização offline do Teclado Wi-Fi

## Decisão

A primeira versão do atualizador importa um arquivo local no Windows e no Android. Uma fase posterior poderá consultar versões publicadas no GitHub e entregar o pacote baixado ao mesmo verificador. A instalação atual 0.5 recebe o atualizador na próxima atualização manual, pelo MSI e pelo APK já conhecidos.

Foram consideradas a consulta pela internet, a distribuição pelo PC na rede local e a importação manual. A escolha do usuário foi começar sem servidor e adicionar a consulta online depois que o projeto estiver no GitHub. A fase local precisa funcionar com os arquivos distribuídos diretamente. A fase online depende de um endereço de publicação escolhido pelo usuário.

## Experiência do usuário

Cada app oferece **Atualizações → Importar arquivo**. A pessoa escolhe o `.twupdate` correspondente ao aparelho. O app mostra a versão instalada e a versão verificada do pacote e pede confirmação para abrir a instalação. Se o arquivo estiver alterado, for de outra plataforma ou tiver uma versão que o app já usa, a operação termina antes de chamar o instalador.

No Windows, o fluxo usa o Windows Installer com o MSI por usuário. Se houver uma sessão de digitação aberta, a interface pede para encerrá-la antes de iniciar a atualização. No Android, usa o instalador do sistema e apresenta a confirmação exigida pelo aparelho. O app continua usando o mesmo identificador, certificado do APK e local de armazenamento do pareamento. No Windows, o `UpgradeCode` e a pasta de pareamento continuam os mesmos. [Windows Installer](https://learn.microsoft.com/en-us/windows/win32/msi/standard-installer-command-line-options) · [Assinatura de apps Android](https://developer.android.com/studio/publish/app-signing) · [Android PackageInstaller](https://developer.android.com/reference/android/content/pm/PackageInstaller.SessionParams)

## Pacote e verificação

O gerador cria dois pacotes pequenos, um com o MSI e outro com o APK. Cada pacote reúne o instalador, um manifesto com produto, formato, plataforma, versão, tamanho e SHA-256, e a assinatura digital dos bytes do manifesto. A chave de distribuição é separada da chave de assinatura do APK. A chave pública fica embutida nos apps e a chave privada fica fora dos instaladores e do Git, com backup protegido pelo mantenedor.

Nos dois apps, o verificador impõe limites de tamanho, reconhece somente os arquivos esperados no pacote, verifica a assinatura antes de confiar no manifesto e compara tamanho e SHA-256 antes da instalação. Usa um arquivo temporário privado. A versão do pacote deve ser superior à instalada. Quando possível, confere também o identificador e a versão do instalador recebido com o manifesto. A falha em qualquer etapa cancela a operação, preserva a versão em uso e informa o motivo. O mecanismo verifica a autoria do pacote para o Teclado Wi-Fi. As regras de assinatura e confirmação dos sistemas continuam valendo. [Modelo de metadados do TUF](https://theupdateframework.com/docs/metadata/) · [Assinatura de software no Windows](https://learn.microsoft.com/windows/apps/package-and-deploy/code-signing-options)

## Entregas e aceite

- Atualizar os dois apps e gerar o MSI, o APK e o comando documentado que prepara os `.twupdate` para as próximas versões.
- Compartilhar o formato assinado com a futura entrada online. Por enquanto, abrir o arquivo escolhido localmente e funcionar com a rede desligada.
- Executar os mesmos vetores de teste no Windows e no Android para pacote válido, assinatura errada, conteúdo alterado, tamanho incorreto, plataforma trocada, versão anterior ou igual e entrada duplicada. Um pacote rejeitado nunca deve acionar o instalador.
- Usar dois números de versão numa atualização de teste. Confirmar que a sessão é encerrada quando necessário, o sistema pede confirmação da instalação e o pareamento permanece depois de atualizar.
- Documentar como assinar os releases e o que fazer se o aparelho rejeitar um pacote. Sem a chave de distribuição original, uma nova cadeia de confiança exige distribuir manualmente uma versão que reconheça a nova chave.

A estrutura da interface mantém a atualização por arquivo como ação do usuário. A próxima fase acrescenta consulta HTTPS, tratamento de atualização vencida e verificação dos pacotes publicados em um GitHub escolhido pelo usuário, com política de rotação definida antes da distribuição automática.
