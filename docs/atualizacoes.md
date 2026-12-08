# Atualização por arquivo

## Uso

O menu está disponível desde a 0.6. Quem ainda usa a 0.5 instala uma vez o MSI e o APK atualizados. Para experimentar a troca de versão pelo menu, instale a [0.6 para Windows](../dist/0.6/TecladoWiFi-Windows.msi) ou a [0.6 para Android](../dist/0.6/TecladoWiFi-Android.apk) e importe o pacote correspondente.

- [PocketKey 0.7.2 para Windows](../dist/PocketKey-Windows-0.7.2.twupdate)
- [PocketKey 0.7.2 para Android](../dist/PocketKey-Android-0.7.2.twupdate)
- [Pacote histórico 0.6.1 para Windows](../dist/0.6.1/TecladoWiFi-Windows-0.6.1.twupdate) · [pacote histórico para Android](../dist/0.6.1/TecladoWiFi-Android-0.6.1.twupdate)

No Windows, abra **Atualizações → Importar arquivo** na janela principal ou **Importar arquivo de atualização** na bandeja. O app pausa o PocketKey antes de abrir o seletor e fecha quando você autoriza iniciar o MSI. No Android, abra **Atualizações**, selecione o arquivo e confirme a instalação no sistema. Se o Android precisar autorizar o app como fonte de instalação, a tela oferece acesso à configuração correspondente e pede confirmação novamente ao voltar.

O fluxo recusa versões iguais ou anteriores. A versão PocketKey 0.7.2 pode ser importada pela 0.6.1. A atualização usa a mesma identidade dos apps e mantém o pareamento no perfil.

Os testes dos pacotes PocketKey 0.7.2 verificaram a passagem da 0.6.1 pelas mesmas regras do atualizador. O Windows mantém o código de atualização do MSI e o Android mantém o identificador e o certificado do APK.

## Verificações da 0.7.2

| Evidência | O que foi verificado |
| --- | --- |
| Pacotes assinados | Os verificadores de Windows e Android aceitaram a 0.7.2 a partir da versão de referência 0.6.1. O teste conferiu a identidade do MSI e comparou o APK extraído com o APK distribuído. |
| APK em execução | No emulador Android 16 (API 36), o APK assinado percorreu pareamento, digitação, abertura e fechamento dos atalhos e retorno ao início. [Capturas do fluxo](design/pocketkey.md#telas-verificadas) |
| Windows | A verificação do instalador conferiu versão, atalho e identidade de atualização. O teste de interface verificou a disposição em janela larga e estreita e a troca para a tela de confirmação. |

O fluxo de atualização pelo menu da 0.7.1 em um aparelho físico continua pendente de verificação.

## Histórico de verificações da 0.6.1

| Verificação | Resultado |
| --- | --- |
| Atualização por arquivo em uso | O usuário confirmou que funcionou. Os aparelhos e as versões dos sistemas ficam a registrar na matriz de distribuição. |
| Pacotes publicados | Os verificadores C# e Java aceitaram os pacotes 0.6.1 a partir de uma referência 0.6. Os instaladores extraídos coincidiram com o MSI e o APK da distribuição. |
| Casos de rejeição | Os testes locais recusaram assinatura inválida, conteúdo adulterado, plataforma ou produto incorretos, tamanho divergente, entrada ZIP extra e versão antiga ou igual. |
| Instalação em outros ambientes | Ainda faltam atualização e desinstalação em outro perfil Windows e a repetição do fluxo num segundo Android. |

## Gerar a próxima versão

1. Aumente `versionName` e `versionCode` no manifesto Android. O build deriva a versão do MSI do mesmo manifesto.
2. Compile e assine a distribuição pelos caminhos normais.
3. Gere os dois pacotes no Windows que guarda a chave de atualização e verifique as saídas.

```powershell
.\build.ps1 -AndroidSdk 'D:\dev\android-sdk'
.\updates\New-UpdatePackages.ps1 -AndroidSdk 'D:\dev\android-sdk'
.\tests\Test-UpdatePackages.ps1
```

A versão entregue pode ser verificada com `.\tests\Test-UpdatePackages.ps1 -Published`. O script obtém a versão do manifesto Android, abre os pacotes correspondentes em `dist`, compara os instaladores extraídos com a distribuição e consulta as propriedades do MSI.

O verificador é compartilhado por contrato entre Java e C#. Aceita somente manifesto, assinatura e instalador previsto, com limites de tamanho, verificação RSA-3072/SHA-256 e comparação SHA-256 do instalador. O Android também compara pacote, código de versão e certificados da instalação. O Windows consulta `UpgradeCode` e `ProductVersion` do MSI. O `.twupdate` é assinado pelo projeto. O MSI interno continua sujeito às regras do Windows para instaladores sem Authenticode.

## Chave de atualização

`updates/update-public.cer` é público e precisa acompanhar o código. `.signing/update-key.dpapi` é a chave privada protegida pelo DPAPI do usuário Windows que emite os pacotes. Mantenha esse material protegido e preserve o perfil usado para assinar. O arquivo DPAPI depende da conta e do ambiente Windows que o protegeu. Para transferir a operação a outro mantenedor ou outra máquina, planeje a migração ou a rotação antes de perder acesso à chave original. `New-UpdateSigningKey.ps1` serve para a inicialização de uma nova cadeia de confiança e recusa sobrescrever a atual.

A chave do APK fica em `.signing/apk-release.p12`, com a senha em `.signing/apk-release-password.txt`. Antes da 0.8.3 ela ficava em `.build`, que é cache de build e pode ser apagado. Sem essa chave, nenhum Android instalado aceita uma atualização. O build recusa assinar quando a chave não está em `.signing` (ou nas variáveis `TECLADOWIFI_RELEASE_KEYSTORE` e `TECLADOWIFI_RELEASE_PASSWORD_FILE`). Guarde uma cópia cifrada das duas chaves fora deste computador, em dois lugares, e confira de tempos em tempos que a cópia abre.

## Preparar a publicação no GitHub

O repositório do PocketKey é [wasdtech/PocketKey](https://github.com/wasdtech/PocketKey). A origem definida para as futuras versões é a página de [GitHub Releases do PocketKey](https://github.com/wasdtech/PocketKey/releases).

- [ ] Revisar o que será versionado. Incluir o código, os testes, a documentação, o manifesto de dependências e o certificado público `updates/update-public.cer`. Conferir que `.build`, `.signing`, chaves privadas, senhas e `dist` fiquem fora do histórico Git.
- [ ] Definir e conferir um backup protegido da chave original do APK e do material de assinatura dos `.twupdate`. O backup precisa permitir recuperar a assinatura sem distribuir as chaves privadas.
- [ ] Rodar o build, os testes, a geração dos dois `.twupdate` e a verificação dos hashes a cada versão. Anexar o MSI, o APK, os dois `.twupdate`, o arquivo de hashes e o SBOM à versão publicada.
- [ ] Verificar atualização e desinstalação em um perfil Windows separado, testar em um segundo Android e avaliar Authenticode para o instalador distribuído publicamente.
- [x] A versão 0.8.0 oferece **Verificar atualizações** e mantém **Importar arquivo** nas duas plataformas.

Para publicar, use uma release estável com a tag vX.Y.Z. Anexe version.txt gerado com os dois pacotes PocketKey-Windows-X.Y.Z.twupdate e PocketKey-Android-X.Y.Z.twupdate. O app consulta version.txt da última release por HTTPS. Após sua confirmação, baixa o pacote da tag correspondente, verifica a assinatura e a versão e pede confirmação antes de abrir o instalador.
