using System;
using System.Globalization;
using System.IO;

// Confere as tabelas de idioma do Windows: chaves e marcadores iguais, idioma inicial e chaves usadas no código.
internal static class StringsSmoke
{
    private static int failures;

    private static void Check(bool condition, string message)
    {
        if (condition) return;
        failures++;
        Console.Error.WriteLine("FALHA: " + message);
    }

    private static int Main(string[] args)
    {
        foreach (var problem in Strings.Problems()) Check(false, problem);
        Check(Strings.All.Length == 11, "a lista precisa ter os 11 idiomas");
        Check(Strings.Resolve(new CultureInfo("pt-BR")) == "pt", "pt-BR");
        Check(Strings.Resolve(new CultureInfo("pt-PT")) == "pt", "pt-PT");
        Check(Strings.Resolve(new CultureInfo("en-GB")) == "en", "en-GB");
        Check(Strings.Resolve(new CultureInfo("es-MX")) == "es", "es-MX");
        Check(Strings.Resolve(new CultureInfo("de-AT")) == "de", "de-AT");
        Check(Strings.Resolve(new CultureInfo("zh-CN")) == "zh", "zh-CN");
        Check(Strings.Resolve(new CultureInfo("zh-TW")) == "zh-Hant", "zh-TW vai para o tradicional");
        Check(Strings.Resolve(new CultureInfo("zh-HK")) == "zh-Hant", "zh-HK vai para o tradicional");
        Check(Strings.Resolve(new CultureInfo("zh-Hant")) == "zh-Hant", "zh-Hant vai para o tradicional");
        Check(Strings.Resolve(new CultureInfo("zh-SG")) == "zh", "zh-SG vai para o simplificado");
        Check(Strings.Resolve(new CultureInfo("ar-EG")) == "ar", "ar-EG");
        Check(Strings.Resolve(new CultureInfo("hi-IN")) == "hi", "hi-IN");
        Check(Strings.Resolve(new CultureInfo("ja-JP")) == "ja", "ja-JP");
        Check(Strings.Resolve(new CultureInfo("it-IT")) == "pt", "it-IT cai no português");
        Check(Strings.Resolve(CultureInfo.InvariantCulture) == "pt", "cultura invariante cai no português");
        foreach (var language in Strings.All)
        {
            Strings.Use(language.Code);
            Check(Strings.RightToLeft == (language.Code == "ar"), "só o árabe é da direita para a esquerda: " + language.Code);
            Check(Strings.T("ExpiresIn", 4, 5).Contains("4:05"), "contagem formatada em " + language.Code);
        }
        Strings.Use("pt");
        Check(Strings.T("HeadingPc") == "Conexão do PC", "o português continua o mesmo");
        Check(Strings.T("ChaveQueNaoExiste") == "ChaveQueNaoExiste", "chave desconhecida volta como está");
        if (args.Length > 0)
            foreach (var key in File.ReadAllLines(args[0]))
                if (key.Length > 0) Check(Strings.Has(key), "chave usada no código e ausente das tabelas: " + key);
        Console.WriteLine(failures == 0 ? "Tabelas de idioma do Windows OK." : failures + " falhas nas tabelas do Windows.");
        return failures == 0 ? 0 : 1;
    }
}
