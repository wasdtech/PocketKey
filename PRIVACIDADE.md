# Política de privacidade do PocketKey

[English](PRIVACY.md)

Atualizada em dezembro de 2026.

O PocketKey é um app gratuito e de código aberto que deixa o teclado do Android digitar no Windows pela rede local. Esta página explica quais dados ele usa, onde eles ficam e o que sai do seu aparelho.

## Resumo

- O PocketKey não coleta dados pessoais, não tem conta, não mostra anúncios e não tem servidores próprios.
- O que você digita vai do celular direto para o PC, pela rede local, com TLS. Ninguém mais recebe esse texto.
- A internet só é usada quando você pede para verificar ou baixar uma atualização. Nesse caso, o app consulta o GitHub.

## O que fica no seu celular

- **O PC pareado:** nome, endereço na rede local, impressão digital do certificado do PC e a credencial de acesso, cifrada com uma chave do Android Keystore.
- **Suas preferências:** idioma escolhido.
- **O rascunho do modo Revisar,** para não se perder se o Android fechar o app em segundo plano. No modo senha, nada do que você digita é guardado.

## O que fica no seu PC

- **A identidade do PC:** certificado e chave, protegidos pelo DPAPI do Windows na sua conta de usuário.
- **O celular autorizado:** apenas um verificador da credencial dele, sem o texto da credencial.
- **O último endereço de rede usado e o idioma escolhido.**

O PocketKey não grava em nenhum dos dois aparelhos o texto que você digita para o PC.

## O que sai do aparelho

- **Para o PC, na sua rede local:** o texto e as teclas que você manda, com TLS e só depois do pareamento confirmado no PC.
- **Para o GitHub, só quando você pede:** ao tocar em **Verificar atualizações**, o app baixa a versão publicada e, se você confirmar, o pacote de atualização. O GitHub, como qualquer site, recebe o endereço IP e a identificação "PocketKey" do app. Veja a [declaração de privacidade do GitHub](https://docs.github.com/pt/site-policy/privacy-policies/github-general-privacy-statement).

O PocketKey não usa analytics, rastreadores, relatórios de erro automáticos nem SDKs de terceiros que enviem dados.

## Permissões do Android

- **Câmera:** só para ler o QR code de pareamento. As imagens são analisadas no próprio celular e não são gravadas nem enviadas.
- **Internet e estado da rede:** para falar com o PC na rede local, dizer por que a conexão falhou (por exemplo, fora do Wi-Fi) e, quando você pede, consultar atualizações.
- **Instalar apps:** só quando você confirma uma atualização baixada ou importada.

## Seus direitos (LGPD)

Como o PocketKey não coleta nem envia dados pessoais para o projeto, não há dados seus com o projeto para consultar, corrigir ou apagar. Para apagar o que fica nos aparelhos:
- **No celular:** em **Esquecer PC**, ou apague os dados do app nas configurações do Android, ou desinstale o app.
- **No PC:** em **Celular → Remover celular**, ou desinstale o PocketKey e apague a pasta `%LOCALAPPDATA%\TecladoWiFi`.

## Contato

Dúvidas sobre privacidade: abra uma [issue no GitHub](https://github.com/wasdtech/PocketKey/issues). Para problemas de segurança, siga a [política de segurança](SECURITY.md).

Mudanças nesta política aparecem neste arquivo, com a versão em que entraram.
