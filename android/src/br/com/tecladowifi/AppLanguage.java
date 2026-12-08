package br.com.tecladowifi;

import android.app.AlertDialog;
import android.app.Dialog;
import android.content.Context;
import android.content.SharedPreferences;
import android.content.res.Configuration;
import android.content.res.Resources;
import android.os.Build;
import android.view.View;

import java.util.Locale;

/** Guarda o idioma escolhido e aplica a localidade e a direção do texto (árabe da direita para a esquerda) às telas. */
final class AppLanguage {
    private static final String PREFERENCES = "pocketkey";
    private static final String KEY = "language";

    private AppLanguage() { }

    /** Usa a escolha salva; sem escolha, segue o idioma do sistema quando ele é suportado. */
    static void load(Context context) {
        String saved = preferences(context).getString(KEY, null);
        Strings.use(saved != null && Strings.supports(saved) ? saved : Strings.resolve(systemLocale()));
    }

    static boolean hasChoice(Context context) { return preferences(context).contains(KEY); }

    static void save(Context context, String code) {
        preferences(context).edit().putString(KEY, code).apply();
        Strings.use(code);
    }

    /** Idioma que valeria sem escolha salva, para acompanhar uma troca do idioma do sistema com o app aberto. */
    static String systemChoice() { return Strings.resolve(systemLocale()); }

    /** Contexto com a localidade do idioma escolhido, para diálogos e textos do sistema seguirem a mesma língua e direção. */
    static Context wrap(Context base) {
        load(base);
        // Configuração vazia: sobrepõe só idioma e direção, para a escala da fonte e a largura seguirem mudando sem recriar.
        Configuration config = new Configuration();
        Locale locale = Strings.locale();
        config.setLocale(locale);
        config.setLayoutDirection(locale);
        return base.createConfigurationContext(config);
    }

    static int direction() { return Strings.isRtl() ? View.LAYOUT_DIRECTION_RTL : View.LAYOUT_DIRECTION_LTR; }

    /** Mostra o diálogo já espelhado quando o idioma é da direita para a esquerda. */
    static Dialog show(AlertDialog.Builder builder) {
        AlertDialog dialog = builder.create();
        if (dialog.getWindow() != null) dialog.getWindow().getDecorView().setLayoutDirection(direction());
        dialog.show();
        return dialog;
    }

    @SuppressWarnings("deprecation")
    private static Locale systemLocale() {
        Configuration system = Resources.getSystem().getConfiguration();
        return Build.VERSION.SDK_INT >= 24 ? system.getLocales().get(0) : system.locale;
    }

    private static SharedPreferences preferences(Context context) {
        return context.getSharedPreferences(PREFERENCES, Context.MODE_PRIVATE);
    }
}
