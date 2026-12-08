package br.com.tecladowifi;

import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.Locale;

/** Confere as tabelas de idioma do Android: chaves e marcadores iguais, idioma inicial e chaves usadas no código. */
public final class StringsSmoke {
    private static int failures;

    private static void check(boolean condition, String message) {
        if (condition) return;
        failures++;
        System.err.println("FALHA: " + message);
    }

    public static void main(String[] args) throws Exception {
        for (String problem : Strings.problems()) check(false, problem);
        check(Strings.CODES.length == 11 && Strings.NAMES.length == 11, "a lista precisa ter os 11 idiomas");
        check("pt".equals(Strings.resolve(Locale.forLanguageTag("pt-BR"))), "pt-BR");
        check("pt".equals(Strings.resolve(Locale.forLanguageTag("pt-PT"))), "pt-PT");
        check("en".equals(Strings.resolve(Locale.forLanguageTag("en-GB"))), "en-GB");
        check("fr".equals(Strings.resolve(Locale.forLanguageTag("fr-CA"))), "fr-CA");
        check("zh".equals(Strings.resolve(Locale.forLanguageTag("zh-CN"))), "zh-CN");
        check("zh".equals(Strings.resolve(Locale.forLanguageTag("zh-Hans-SG"))), "zh-Hans-SG");
        check("zh-Hant".equals(Strings.resolve(Locale.forLanguageTag("zh-TW"))), "zh-TW vai para o tradicional");
        check("zh-Hant".equals(Strings.resolve(Locale.forLanguageTag("zh-MO"))), "zh-MO vai para o tradicional");
        check("zh-Hant".equals(Strings.resolve(Locale.forLanguageTag("zh-Hant-HK"))), "zh-Hant vai para o tradicional");
        check("ar".equals(Strings.resolve(Locale.forLanguageTag("ar-SA"))), "ar-SA");
        check("ru".equals(Strings.resolve(Locale.forLanguageTag("ru-RU"))), "ru-RU");
        check("pt".equals(Strings.resolve(Locale.forLanguageTag("ko-KR"))), "ko-KR cai no português");
        check("pt".equals(Strings.resolve(null)), "sem localidade cai no português");
        for (String code : Strings.CODES) {
            Strings.use(code);
            check(Strings.isRtl() == "ar".equals(code), "só o árabe é da direita para a esquerda: " + code);
            check(Strings.get("PairedAt", "192.168.0.2").contains("192.168.0.2"), "endereço formatado em " + code);
        }
        Strings.use("pt");
        check("Conectar ao meu PC".equals(Strings.get("ConnectMyPc")), "o português continua o mesmo");
        check("ChaveQueNaoExiste".equals(Strings.get("ChaveQueNaoExiste")), "chave desconhecida volta como está");
        if (args.length > 0)
            for (String key : Files.readAllLines(Paths.get(args[0]), StandardCharsets.UTF_8))
                if (!key.isEmpty()) check(Strings.has(key), "chave usada no código e ausente das tabelas: " + key);
        System.out.println(failures == 0 ? "Tabelas de idioma do Android OK." : failures + " falhas nas tabelas do Android.");
        System.exit(failures == 0 ? 0 : 1);
    }
}
