# Plano de implementação da atualização offline

**Objetivo.** Entregar o atualizador local com o MSI e o APK 0.6, reutilizável para uma fonte HTTPS futura. [Desenho aprovado](../specs/2026-12-05-atualizacao-offline-design.md).

## Contrato comum

O `.twupdate` contém `manifest.txt`, `manifest.sig` e `installer.apk` ou `installer.msi`, nessa ordem. O manifesto em ASCII tem sete linhas na ordem `format`, `product`, `platform`, `version`, `code`, `size`, `sha256`, cada uma com `chave=valor` e LF. O formato é `1`, o produto é `tecladowifi` e a plataforma é `android` ou `windows`. A assinatura é RSA-3072 com SHA-256 e PKCS#1 v1.5 sobre os bytes exatos desse manifesto. O tamanho máximo do pacote é 40 MiB, do instalador 32 MiB e do manifesto 2 KiB. O APK precisa ter `versionCode` maior e nome de pacote e certificado iguais aos instalados. No Windows, o MSI precisa ter número de versão maior e `UpgradeCode` do produto.

## Execução

1. Criar teste compartilhado com pacote válido, plataforma errada, conteúdo alterado, assinatura inválida, versão igual, tamanho divergente e entrada ZIP extra. Validar que o arquivo temporário só existe quando a verificação termina com sucesso.
2. Adicionar o gerador em `updates`, com chave privada protegida por DPAPI e certificado público incorporado no build. Validar os mesmos vetores em C# e Java antes de integrar o fluxo gráfico.
3. Adicionar **Importar atualização** no Windows e no Android. Mostrar a versão e delegar à confirmação do instalador do sistema. Manter dados de pareamento nos caminhos atuais.
4. Gerar os instaladores 0.6 e os `.twupdate`, conferir assinatura Android, metadados MSI, testes de protocolo, verificação dos pacotes e atualizar a documentação e o Graphify.

## Resultado da 0.6.1

- A 0.6 inaugurou o menu de importação. O build da 0.6.1 gerou os pacotes `.twupdate` para Windows e Android com a mesma chave pública incorporada na 0.6.
- A suíte local passou nos verificadores C# e Java. A execução com `-Published` confirmou a identidade do MSI e a igualdade do APK contido no pacote com o APK de distribuição. O teste de protocolo local também passou.
- O usuário confirmou que a atualização por arquivo funcionou. Para completar a matriz de distribuição, registrar os aparelhos e repetir a atualização e a desinstalação em outro perfil Windows e em um segundo Android.

O próximo passo é o [checklist de preparação para o GitHub](../../atualizacoes.md#preparar-a-publicação-no-github). O app preserva a importação por arquivo para uso local.
