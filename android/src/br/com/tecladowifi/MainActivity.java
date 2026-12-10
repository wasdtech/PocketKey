package br.com.tecladowifi;

import android.Manifest;
import android.app.Activity;
import android.app.AlertDialog;
import android.app.Dialog;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.graphics.ImageFormat;
import android.graphics.Typeface;
import android.graphics.drawable.ColorDrawable;
import android.hardware.Camera;
import android.os.Bundle;
import android.text.Editable;
import android.text.InputFilter;
import android.text.TextWatcher;
import android.view.Gravity;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.view.View;
import android.view.inputmethod.InputMethodManager;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.TimeUnit;
import javax.net.ssl.SSLHandshakeException;

public final class MainActivity extends Activity {
    private final ScheduledExecutorService network = Executors.newSingleThreadScheduledExecutor();
    private final ExecutorService qrWorker = Executors.newSingleThreadExecutor();
    private final ReviewDraft draft = new ReviewDraft();
    private LinearLayout layout;
    private TextView status;
    private EditText editor;
    private Camera camera;
    private SurfaceView preview;
    private volatile Connection connection;
    private volatile boolean paired;
    private TrustedPcStore trustStore;
    private TrustedPc remembered;
    private boolean reviewMode;
    private boolean resettingLive;
    private static final long BACKGROUND_GRACE_MS = 30_000;
    private final android.os.Handler idle = new android.os.Handler(android.os.Looper.getMainLooper());
    private final Runnable backgroundTimeout = () -> {
        if (connection == null) return;
        closeConnection();
        // Fechou por inatividade, não por escolha: ao voltar para o app a sessão é refeita sem outro toque.
        resumeOnReturn = remembered != null;
        showHome(T("BackgroundTimeout"));
    };
    private boolean visible;
    private boolean resumeOnReturn;
    private boolean autoReconnected;
    private long shownAt;
    /** Texto mascarado e fora do estado salvo, para digitar senhas no PC sem que apareçam na tela do celular. */
    private boolean passwordMode;
    /** Um aviso (janela de administrador, tecla recusada) está na linha de status e sai na próxima entrega. */
    private volatile boolean deliveryWarning;
    private int qrFrames;
    private long lastQrFrame;
    /** What the system Back gesture does on the current screen; null leaves the app. */
    private Runnable onBack;
    private Dialog keysSheet;
    private int appliedWidth;
    private float appliedFontScale;

    private String appliedLanguage;

    private static String T(String key) { return Strings.get(key); }

    private static String T(String key, Object... values) { return Strings.get(key, values); }

    @Override protected void attachBaseContext(android.content.Context base) {
        super.attachBaseContext(AppLanguage.wrap(base));
    }

    @Override protected void onSaveInstanceState(Bundle state) {
        super.onSaveInstanceState(state);
        state.putBoolean("reviewMode", reviewMode);
        state.putBoolean("passwordMode", passwordMode);
        // No modo senha o rascunho não vai para o estado salvo, que o sistema guarda fora do app.
        if (!passwordMode) state.putString("draft", draft.text());
    }

    @Override public void onConfigurationChanged(android.content.res.Configuration config) {
        super.onConfigurationChanged(config);
        // Sem escolha salva, o app acompanha uma troca do idioma do sistema assim que não há sessão aberta.
        if (!AppLanguage.hasChoice(this) && !AppLanguage.systemChoice().equals(appliedLanguage) && connection == null) {
            recreate();
            return;
        }
        // Só largura e escala da fonte mudam o layout montado em código; o resto (tema, teclado físico) não exige nada.
        if (config.screenWidthDp == appliedWidth && config.fontScale == appliedFontScale) return;
        appliedWidth = config.screenWidthDp;
        appliedFontScale = config.fontScale;
        if (keysSheet != null) { keysSheet.dismiss(); keysSheet = null; }
        if (paired && connection != null && editor != null) showKeyboard();
        else if (connection == null && preview == null && status != null) showHome(status.getText().toString());
    }

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        getWindow().setStatusBarColor(PocketStyle.INK);
        getWindow().setNavigationBarColor(PocketStyle.INK);
        appliedLanguage = Strings.code();
        trustStore = new TrustedPcStore(this);
        if (state != null) {
            // Se o sistema matou o processo em segundo plano, o rascunho do Revisar volta com o app.
            reviewMode = state.getBoolean("reviewMode", false);
            passwordMode = state.getBoolean("passwordMode", false);
            String saved = state.getString("draft");
            if (saved != null) draft.edit(saved);
        }
        appliedWidth = getResources().getConfiguration().screenWidthDp;
        appliedFontScale = getResources().getConfiguration().fontScale;
        try {
            remembered = trustStore.load();
            showHome("");
        } catch (Exception error) {
            showProblem(T("SavedPairingUnavailable"));
        }
        network.scheduleWithFixedDelay(() -> {
            Connection current = connection;
            if (current != null && paired) send(current, 3, "");
        }, 2, 2, TimeUnit.SECONDS);
    }

    private void screen(String detail) {
        screen(detail, false);
    }

    private void screen(String detail, boolean scrollable) {
        onBack = null;
        layout = new LinearLayout(this);
        layout.setOrientation(LinearLayout.VERTICAL);
        // On tablets and foldables the controls keep a phone-like reading width instead of stretching.
        int gutter = dp(24) + Math.max(0, dp(getResources().getConfiguration().screenWidthDp - 560) / 2);
        layout.setPadding(gutter, dp(18), gutter, dp(16));
        layout.setBackgroundColor(PocketStyle.INK);
        layout.setLayoutDirection(AppLanguage.direction());
        layout.setFocusableInTouchMode(true);
        layout.setOnApplyWindowInsetsListener((view, insets) -> {
            view.setPadding(gutter + insets.getSystemWindowInsetLeft(),
                    dp(18) + insets.getSystemWindowInsetTop(),
                    gutter + insets.getSystemWindowInsetRight(),
                    Math.max(dp(16), insets.getSystemWindowInsetBottom()));
            return insets.consumeSystemWindowInsets();
        });
        layout.addView(PocketStyle.title(this, PocketStyle.NAME, true));
        status = new TextView(this);
        status.setTextColor(PocketStyle.MUTED);
        status.setTextSize(16);
        status.setPadding(0, dp(8), 0, dp(4));
        status.setAccessibilityLiveRegion(TextView.ACCESSIBILITY_LIVE_REGION_POLITE);
        // An empty status line would leave a gap under the title; it reappears as soon as there is news.
        status.addTextChangedListener(new TextWatcher() {
            @Override public void beforeTextChanged(CharSequence text, int start, int count, int after) { }
            @Override public void onTextChanged(CharSequence text, int start, int before, int count) { }
            @Override public void afterTextChanged(Editable text) {
                status.setVisibility(text.length() == 0 ? View.GONE : View.VISIBLE);
            }
        });
        status.setText(detail);
        status.setVisibility(detail.isEmpty() ? View.GONE : View.VISIBLE);
        layout.addView(status);
        View breathing = new View(this);
        layout.addView(breathing, new LinearLayout.LayoutParams(-1, dp(12)));
        if (scrollable) {
            ScrollView scroll = new ScrollView(this);
            scroll.setBackgroundColor(PocketStyle.INK);
            scroll.setFillViewport(true);
            scroll.addView(layout);
            setContentView(scroll);
        } else setContentView(layout);
        getWindow().getDecorView().setLayoutDirection(AppLanguage.direction());
    }

    private Button button(String label, Runnable action) {
        return button(label, action, false);
    }

    private Button button(String label, Runnable action, boolean primary) {
        Button button = new Button(this);
        button.setText(label);
        PocketStyle.button(button, primary);
        button.setOnClickListener(view -> action.run());
        LinearLayout.LayoutParams spacing = new LinearLayout.LayoutParams(-1, -2);
        spacing.topMargin = dp(8);
        button.setLayoutParams(spacing);
        return button;
    }

    private void addActions(Button... buttons) {
        addActions(layout, buttons);
    }

    private void addActions(LinearLayout parent, Button... buttons) {
        boolean stack = getResources().getConfiguration().fontScale >= 1.3f ||
                (buttons.length >= 3 && getResources().getConfiguration().screenWidthDp < 320);
        LinearLayout row = new LinearLayout(this);
        row.setOrientation(stack ? LinearLayout.VERTICAL : LinearLayout.HORIZONTAL);
        for (Button button : buttons) {
            LinearLayout.LayoutParams spacing = stack ? new LinearLayout.LayoutParams(-1, -2)
                    : new LinearLayout.LayoutParams(0, -2, 1);
            spacing.topMargin = dp(8);
            if (!stack && row.getChildCount() != 0) spacing.setMarginStart(dp(8));
            row.addView(button, spacing);
        }
        parent.addView(row);
    }

    private void showHome(String message) { showHome(message, false); }

    /** @param retry depois de uma falha, o botão do PC salvo vira "Tentar de novo", a ação que a mensagem pede. */
    private void showHome(String message, boolean retry) {
        // A dropped connection must not leave the key sheet floating over the home screen.
        if (keysSheet != null) { keysSheet.dismiss(); keysSheet = null; }
        stopCamera();
        draft.cancelSend();
        preview = null;
        if (editor != null) {
            getSystemService(InputMethodManager.class).hideSoftInputFromWindow(editor.getWindowToken(), 0);
            editor = null;
        }
        screen(message, true);
        if (remembered != null) {
            LinearLayout saved = new LinearLayout(this);
            saved.setOrientation(LinearLayout.VERTICAL);
            saved.setPadding(dp(12), dp(12), dp(12), dp(12));
            saved.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
            // The PC header opens its details (address, forget), replacing the separate footer button.
            LinearLayout details = new LinearLayout(this);
            details.setOrientation(LinearLayout.VERTICAL);
            details.setPadding(dp(4), dp(4), dp(4), dp(12));
            details.setMinimumHeight(dp(48));
            details.setBackground(new android.graphics.drawable.RippleDrawable(
                    android.content.res.ColorStateList.valueOf(0x3391f1cd), null,
                    PocketStyle.panel(this, 0xffffffff, 0)));
            details.setOnClickListener(view -> showSavedPc());
            details.setContentDescription(T("SavedPcDescription", remembered.address));
            TextView device = new TextView(this);
            device.setText(T("MyPc"));
            android.graphics.drawable.Drawable monitor = new PocketStyle.Monitor();
            monitor.setBounds(0, 0, dp(38), dp(32));
            android.graphics.drawable.Drawable more = getDrawable(getResources().getIdentifier("key_chevron", "drawable", getPackageName())).mutate();
            more.setTint(PocketStyle.MUTED);
            more.setBounds(0, 0, dp(20), dp(20));
            device.setCompoundDrawablesRelative(monitor, null, more, null);
            device.setCompoundDrawablePadding(dp(12));
            device.setTextSize(20);
            device.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
            device.setTextColor(PocketStyle.TEXT);
            device.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
            details.addView(device);
            TextView ready = new TextView(this);
            // Sem consultar a rede não dá para afirmar que o PC está disponível; o endereço diz o que foi salvo.
            ready.setText(T("PairedAt", remembered.address));
            ready.setTextColor(PocketStyle.MUTED);
            ready.setTextSize(15);
            ready.setPaddingRelative(dp(50), 0, 0, 0);
            ready.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
            details.addView(ready);
            saved.addView(details);
            Button connectButton = button(retry ? T("TryAgain") : T("ConnectMyPc"), () -> connect(null, remembered), true);
            connectButton.setTextSize(17);
            saved.addView(connectButton);
            LinearLayout.LayoutParams cardSpace = new LinearLayout.LayoutParams(-1, -2);
            cardSpace.topMargin = dp(12);
            cardSpace.bottomMargin = dp(12);
            layout.addView(saved, cardSpace);
        }
        else layout.addView(firstRunSteps());
        Button scanButton = PocketStyle.icon(button(T("ScanQr"), () -> {
            if (checkSelfPermission(Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) scan();
            else requestPermissions(new String[]{ Manifest.permission.CAMERA }, 1);
        }, remembered == null), "scan", false);
        // As the main action (no PC saved yet) it is centered like other primary buttons; otherwise it reads as a list item.
        layout.addView(remembered == null ? PocketStyle.centerIcon(scanButton) : PocketStyle.alignStart(scanButton));
        layout.addView(PocketStyle.alignStart(PocketStyle.icon(quietButton(T("PasteInvitationCode"), this::showPairingCode), "link", false)));
        addFlexibleSpace();
        View divider = new View(this);
        divider.setBackgroundColor(PocketStyle.RAISED);
        layout.addView(divider, new LinearLayout.LayoutParams(-1, dp(1)));
        layout.addView(PocketStyle.alignStart(PocketStyle.icon(quietButton(T("Updates"),
                () -> startActivity(new Intent(this, UpdateActivity.class))), "settings", false)));
        // Idioma: o nome traz "Language" para quem caiu numa língua que não lê.
        String language = T("Language") + ("en".equals(Strings.code()) ? "" : " (Language)");
        layout.addView(PocketStyle.alignStart(PocketStyle.icon(quietButton(language, this::chooseLanguage), "language", false)));
        layout.addView(PocketStyle.alignStart(PocketStyle.icon(quietButton(T("AboutLicenses"), this::showAbout), "info", false)));
    }

    /**
     * Versão, resumo de privacidade e as licenças do PocketKey (MIT) e do ZXing (Apache 2.0), lidas dos assets que o
     * build copia para o APK. O texto das licenças fica em inglês, que é o que vale.
     */
    private void showAbout() {
        String version = "";
        try { version = " " + getPackageManager().getPackageInfo(getPackageName(), 0).versionName; }
        catch (PackageManager.NameNotFoundException ignored) { }
        AlertDialog.Builder builder = new AlertDialog.Builder(this);
        StringBuilder text = new StringBuilder(T("AboutPrivacy")).append("\n\n");
        appendLicense(text, "PocketKey — MIT License", "PocketKey-LICENSE.txt");
        appendLicense(text, "ZXing — Apache License 2.0", "ZXing-LICENSE.txt");
        TextView body = new TextView(builder.getContext());
        body.setText(text.toString().trim());
        body.setTextSize(14);
        body.setTextIsSelectable(true);
        body.setPadding(dp(24), dp(8), dp(24), dp(8));
        ScrollView scroll = new ScrollView(builder.getContext());
        scroll.addView(body);
        AppLanguage.show(builder.setTitle("PocketKey" + version).setView(scroll).setPositiveButton(T("Back"), null));
    }

    private void appendLicense(StringBuilder text, String title, String asset) {
        text.append("──────────\n").append(title).append("\n\n");
        try (java.io.InputStream input = getAssets().open(asset)) {
            java.io.ByteArrayOutputStream bytes = new java.io.ByteArrayOutputStream();
            byte[] buffer = new byte[4096];
            for (int read; (read = input.read(buffer)) > 0;) bytes.write(buffer, 0, read);
            // O arquivo quebra as linhas em 80 colunas e alinha com espaços; na tela estreita isso corta as frases ao
            // meio. Cada parágrafo vira uma linha só, sem os recuos.
            text.append(new String(bytes.toByteArray(), java.nio.charset.StandardCharsets.UTF_8).replace("\r\n", "\n").trim()
                    .replaceAll("(?m)^[ \t]+", "").replaceAll("(?<!\n)\n(?!\n)", " ").replaceAll("[ \t]{2,}", " "));
        } catch (java.io.IOException missing) {
            text.append("—");
        }
        text.append("\n\n");
    }

    /** Lista os idiomas, cada um na própria língua; a escolha fica salva e a tela é refeita no novo idioma. */
    private void chooseLanguage() {
        int current = java.util.Arrays.asList(Strings.CODES).indexOf(Strings.code());
        AppLanguage.show(new AlertDialog.Builder(this).setTitle(T("Language"))
                .setSingleChoiceItems(Strings.NAMES, current, (dialog, index) -> {
                    dialog.dismiss();
                    if (index == current && AppLanguage.hasChoice(this)) return;
                    AppLanguage.save(this, Strings.CODES[index]);
                    recreate();
                })
                .setNegativeButton(T("Cancel"), null));
    }

    /** First use: the three steps of pairing, so an empty screen does not leave the user guessing. */
    private View firstRunSteps() {
        LinearLayout steps = new LinearLayout(this);
        steps.setOrientation(LinearLayout.VERTICAL);
        steps.setPadding(dp(16), dp(14), dp(16), dp(14));
        steps.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        TextView heading = new TextView(this);
        heading.setText(T("HowToConnect"));
        heading.setTextSize(17);
        heading.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        heading.setTextColor(PocketStyle.TEXT);
        if (android.os.Build.VERSION.SDK_INT >= 28) heading.setAccessibilityHeading(true);
        steps.addView(heading);
        String[] lines = { T("Step1"), T("Step2"), T("Step3") };
        for (int i = 0; i < lines.length; i++) {
            LinearLayout row = new LinearLayout(this);
            row.setGravity(Gravity.CENTER_VERTICAL);
            row.setPadding(0, dp(10), 0, 0);
            TextView number = new TextView(this);
            number.setText(String.format(Strings.locale(), "%d", i + 1));
            number.setTextColor(PocketStyle.INK);
            number.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
            number.setGravity(Gravity.CENTER);
            android.graphics.drawable.GradientDrawable badge = new android.graphics.drawable.GradientDrawable();
            badge.setShape(android.graphics.drawable.GradientDrawable.OVAL);
            badge.setColor(PocketStyle.MINT);
            number.setBackground(badge);
            number.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
            row.addView(number, new LinearLayout.LayoutParams(dp(26), dp(26)));
            TextView text = new TextView(this);
            text.setText(lines[i]);
            text.setTextSize(15);
            text.setTextColor(PocketStyle.MUTED);
            text.setContentDescription(T("StepDescription", i + 1, lines[i]));
            LinearLayout.LayoutParams textSpace = new LinearLayout.LayoutParams(0, -2, 1);
            textSpace.setMarginStart(dp(12));
            row.addView(text, textSpace);
            steps.addView(row);
        }
        LinearLayout.LayoutParams space = new LinearLayout.LayoutParams(-1, -2);
        space.topMargin = dp(12);
        space.bottomMargin = dp(8);
        steps.setLayoutParams(space);
        return steps;
    }

    private void showProblem(String message) { showProblem(message, false); }

    private void showProblem(String message, boolean retry) {
        showHome(message, retry);
        status.setTextColor(PocketStyle.ALERT);
    }

    private void addFlexibleSpace() {
        layout.addView(new View(this), new LinearLayout.LayoutParams(-1, dp(16), 1));
    }

    private Button quietButton(String text, Runnable action) {
        Button control = button(text, action);
        control.setBackground(new android.graphics.drawable.RippleDrawable(
                android.content.res.ColorStateList.valueOf(0x4491f1cd),
                PocketStyle.panel(this, PocketStyle.INK, 0), null));
        return control;
    }

    @Override public void onRequestPermissionsResult(int request, String[] permissions, int[] grants) {
        super.onRequestPermissionsResult(request, permissions, grants);
        if (request != 1) return;
        if (grants.length > 0 && grants[0] == PackageManager.PERMISSION_GRANTED) scan();
        else if (!shouldShowRequestPermissionRationale(Manifest.permission.CAMERA)) {
            // "Não perguntar de novo": o pedido não aparece mais, então o caminho é pelas configurações.
            status.setText(T("CameraBlocked"));
            layout.addView(PocketStyle.alignStart(quietButton(T("OpenAppSettings"), () -> startActivity(
                    new Intent(android.provider.Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
                            android.net.Uri.fromParts("package", getPackageName(), null))))), 2);
        }
        else status.setText(T("PairWithoutCamera"));
    }

    private void scan() {
        screen(T("ScanHint"));
        onBack = () -> showHome("");
        final SurfaceView scanner = new SurfaceView(this);
        scanner.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
        preview = scanner;
        scanner.getHolder().addCallback(new SurfaceHolder.Callback() {
            @Override public void surfaceCreated(SurfaceHolder holder) {
                if (preview == scanner) startCamera(holder);
            }
            @Override public void surfaceChanged(SurfaceHolder holder, int format, int width, int height) { }
            @Override public void surfaceDestroyed(SurfaceHolder holder) {
                if (preview == scanner) stopCamera();
            }
        });
        // The preview keeps the camera's proportions (no stretching) and a viewfinder shows where to aim.
        android.widget.FrameLayout frame = new android.widget.FrameLayout(this);
        frame.setBackground(PocketStyle.panel(this, 0xff000000, PocketStyle.BORDER));
        frame.setClipToOutline(true);
        frame.addView(scanner, new android.widget.FrameLayout.LayoutParams(-1, -1, Gravity.CENTER));
        frame.addView(new PocketStyle.ScanFrame(this), new android.widget.FrameLayout.LayoutParams(-1, -1));
        layout.addView(frame, new LinearLayout.LayoutParams(-1, 0, 1));
        layout.addView(PocketStyle.centerIcon(PocketStyle.icon(button(T("PasteInvitationCode"), this::showPairingCode), "link", false)));
        layout.addView(quietButton(T("Cancel"), () -> showHome("")));
    }

    /** Sizes the preview to the rotated camera frame inside its box, letterboxed instead of distorted. */
    private void fitPreview(Camera.Size size) {
        SurfaceView surface = preview;
        if (surface == null || !(surface.getParent() instanceof View)) return;
        View box = (View) surface.getParent();
        if (box.getWidth() == 0 || box.getHeight() == 0) return;
        float width = size.height, height = size.width;
        float scale = Math.min(box.getWidth() / width, box.getHeight() / height);
        surface.setLayoutParams(new android.widget.FrameLayout.LayoutParams(
                Math.round(width * scale), Math.round(height * scale), Gravity.CENTER));
    }

    private void startCamera(SurfaceHolder holder) {
        if (camera != null) return;
        try {
            camera = Camera.open();
            Camera.Parameters settings = camera.getParameters();
            if (settings.getSupportedFocusModes() != null &&
                    settings.getSupportedFocusModes().contains(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE)) {
                settings.setFocusMode(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE);
            }
            if (settings.getSupportedPreviewFormats() != null && settings.getSupportedPreviewFormats().contains(ImageFormat.NV21)) {
                settings.setPreviewFormat(ImageFormat.NV21);
            }
            // Um QR na tela do PC lê bem em 1280x720; quadros maiores só pesam em aparelhos modestos.
            Camera.Size light = lightPreviewSize(settings.getSupportedPreviewSizes());
            if (light != null) settings.setPreviewSize(light.width, light.height);
            camera.setParameters(settings);
            camera.setDisplayOrientation(90);
            camera.setPreviewDisplay(holder);
            camera.startPreview();
            Camera.Size size = camera.getParameters().getPreviewSize();
            fitPreview(size);
            requestQrFrame(camera, size.width, size.height);
        } catch (Exception error) {
            showProblem(T("CameraUnavailable"));
        }
    }

    /** Maior tamanho de prévia que cabe em 1280x720, ou null para manter o padrão da câmera. */
    private static Camera.Size lightPreviewSize(java.util.List<Camera.Size> sizes) {
        if (sizes == null) return null;
        Camera.Size best = null;
        for (Camera.Size size : sizes) {
            int longSide = Math.max(size.width, size.height), shortSide = Math.min(size.width, size.height);
            if (longSide > 1280 || shortSide > 720 || shortSide < 320) continue;
            if (best == null || size.width * size.height > best.width * best.height) best = size;
        }
        return best;
    }

    private void requestQrFrame(Camera source, int width, int height) {
        if (camera != source || qrWorker.isShutdown()) return;
        // No máximo uns oito quadros por segundo: o QR fica parado na tela, e decodificar sem pausa esquenta o aparelho.
        long wait = Math.max(0, 120 - (android.os.SystemClock.uptimeMillis() - lastQrFrame));
        if (wait > 0) {
            idle.postDelayed(() -> requestQrFrame(source, width, height), wait);
            return;
        }
        lastQrFrame = android.os.SystemClock.uptimeMillis();
        // O quadro inteiro (QR fora do centro ou longe) entra a cada três tentativas; nas outras, só o centro.
        boolean full = ++qrFrames % 3 == 0;
        source.setOneShotPreviewCallback((bytes, current) -> {
            if (camera != current || qrWorker.isShutdown()) return;
            qrWorker.execute(() -> {
                String code = full ? QrFrameDecoder.decode(bytes, width, height) : QrFrameDecoder.decodeCenter(bytes, width, height);
                runOnUiThread(() -> {
                    if (camera != current) return;
                    if (code == null || !startPairingFromCode(code)) {
                        try { requestQrFrame(current, width, height); }
                        catch (RuntimeException error) { showProblem(T("CameraStopped")); }
                    }
                });
            });
        });
    }

    private void showPairingCode() {
        stopCamera();
        preview = null;
        screen(T("PasteCodeHint"), true);
        onBack = () -> showHome("");
        EditText code = new EditText(this);
        code.setId(View.generateViewId());
        code.setHint("twifi2|…");
        // O código do convite é técnico e sempre da esquerda para a direita, mesmo no árabe.
        code.setTextDirection(View.TEXT_DIRECTION_LTR);
        code.setTextColor(PocketStyle.TEXT);
        code.setHintTextColor(PocketStyle.MUTED);
        code.setTextSize(15);
        code.setInputType(android.text.InputType.TYPE_CLASS_TEXT | android.text.InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        code.setFilters(new InputFilter[]{new InputFilter.LengthFilter(180)});
        code.setBackgroundColor(Color.TRANSPARENT);
        code.setPadding(dp(12), dp(6), dp(12), dp(12));
        code.setImeOptions(android.view.inputmethod.EditorInfo.IME_ACTION_GO);
        if (android.os.Build.VERSION.SDK_INT >= 26) code.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        // Same labelled field style as the editor, instead of a bare underline.
        LinearLayout field = new LinearLayout(this);
        field.setOrientation(LinearLayout.VERTICAL);
        field.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        TextView label = new TextView(this);
        label.setText(T("InvitationCode"));
        label.setTextColor(PocketStyle.MUTED);
        label.setTextSize(14);
        label.setPadding(dp(12), dp(10), dp(12), 0);
        label.setLabelFor(code.getId());
        field.addView(label);
        field.addView(code);
        layout.addView(field);
        Runnable submit = () -> {
            getSystemService(InputMethodManager.class).hideSoftInputFromWindow(code.getWindowToken(), 0);
            if (startPairingFromCode(code.getText().toString().trim())) code.setText("");
            else status.setTextColor(PocketStyle.ALERT);
        };
        code.setOnEditorActionListener((view, action, event) -> { submit.run(); return true; });
        // A real paste action: the screen is named "Colar código", so one tap should paste it.
        Button paste = PocketStyle.centerIcon(PocketStyle.icon(button(T("PasteFromClipboard"), () -> {
            android.content.ClipboardManager clipboard = getSystemService(android.content.ClipboardManager.class);
            android.content.ClipData clip = clipboard == null ? null : clipboard.getPrimaryClip();
            CharSequence copied = clip != null && clip.getItemCount() > 0 ? clip.getItemAt(0).coerceToText(this) : null;
            if (copied == null || copied.length() == 0) {
                status.setText(T("ClipboardEmpty"));
                status.setTextColor(PocketStyle.ALERT);
                return;
            }
            code.setText(copied.toString().trim());
            code.setSelection(code.length());
        }), "paste", false));
        layout.addView(paste);
        layout.addView(button(T("ConnectWithCode"), submit, true));
        layout.addView(quietButton(T("Cancel"), () -> showHome("")));
    }

    private boolean startPairingFromCode(String code) {
        Connection.Invitation invitation;
        try { invitation = new Connection.Invitation(code); }
        catch (IllegalArgumentException error) {
            status.setText(T("UseFullCode"));
            return false;
        }
        if (!Connection.isLocalNetwork(invitation.address)) {
            status.setText(T("OutsideNetwork"));
            return false;
        }
        TrustedPc saved = remembered;
        // Mesmo PC (mesmo certificado) com outro endereço só atualiza o endereço. Outro PC substituiria o salvo
        // sem aviso; um código plantado na área de transferência poderia desviar a digitação, então pergunta antes.
        if (saved != null && !java.security.MessageDigest.isEqual(saved.fingerprint, invitation.fingerprint)) {
            stopCamera();
            preview = null;
            AppLanguage.show(new AlertDialog.Builder(this).setTitle(T("ReplacePcTitle"))
                    .setMessage(T("ReplacePcMessage", invitation.address, saved.address))
                    .setNegativeButton(T("Cancel"), (dialog, index) -> showHome(""))
                    .setOnCancelListener(dialog -> showHome(""))
                    .setPositiveButton(T("ReplacePc"), (dialog, index) -> connect(invitation, TrustedPc.create(invitation))));
            return true;
        }
        connect(invitation, TrustedPc.create(invitation));
        return true;
    }

    private void stopCamera() {
        if (camera == null) return;
        camera.setPreviewCallback(null);
        camera.release();
        camera = null;
    }

    private void forgetPc() {
        screen(T("Forgetting"));
        network.execute(() -> {
            try {
                trustStore.forget();
                runOnUiThread(() -> {
                    remembered = null;
                    showHome(T("Forgotten"));
                });
            } catch (Exception error) {
                runOnUiThread(() -> showProblem(T("ForgetFailed")));
            }
        });
    }

    private void showSavedPc() {
        TrustedPc device = remembered;
        if (device == null) return;
        AppLanguage.show(new AlertDialog.Builder(this).setTitle(T("MyPc"))
                .setMessage(T("SavedAddress", device.address))
                .setNegativeButton(T("Back"), null)
                .setNeutralButton(T("ForgetPc"), (dialog, index) -> AppLanguage.show(new AlertDialog.Builder(this)
                        .setTitle(T("ForgetPcTitle"))
                        .setMessage(T("ForgetPcMessage"))
                        .setNegativeButton(T("Cancel"), null)
                        .setPositiveButton(T("Forget"), (confirmation, choice) -> forgetPc()))));
    }

    private void connect(Connection.Invitation invitation, TrustedPc pc) {
        stopCamera();
        preview = null;
        if (invitation != null) showWaitingForApproval(pc.confirmationCode());
        else screen(T("Connecting"), true);
        Connection pending = new Connection();
        connection = pending;
        onBack = this::disconnect;
        layout.addView(PocketStyle.centerIcon(PocketStyle.icon(button(T("Cancel"), this::disconnect), "close", false)));
        network.execute(() -> {
            try {
                if (invitation == null) pending.reconnect(pc);
                else pending.pair(invitation, pc);
                boolean saved = invitation != null && connection == pending;
                TrustedPc previous = remembered;
                if (saved) trustStore.save(pc);
                boolean moved = saved && previous != null && !previous.address.equals(pc.address)
                        && java.security.MessageDigest.isEqual(previous.fingerprint, pc.fingerprint);
                runOnUiThread(() -> {
                    if (saved) remembered = pc;
                    if (connection == pending) {
                        paired = true;
                        showKeyboard();
                        if (moved) status.setText(T("AddressUpdated", pc.address));
                    }
                });
            } catch (IllegalArgumentException | Connection.PairingRejected error) {
                failed(pending, invitation == null
                        ? T("NotAuthorized") : T("InvitationRejected"));
            } catch (SSLHandshakeException error) {
                failed(pending, T("IdentityFailed"));
            } catch (Exception error) {
                failed(pending, unreachable(pc.address, error), invitation == null);
            }
        });
    }

    /**
     * Por que o PC não respondeu. "PC não encontrado" servia para seis causas; cada uma pede outra ação: ligar o
     * Wi-Fi, trocar de rede, abrir o PocketKey no PC, ou liberar a rede Privada e o Firewall no Windows.
     */
    private String unreachable(String address, Exception error) {
        String network = networkProblem(address);
        if (network != null) return network;
        String detail = String.valueOf(error.getMessage());
        // ECONNREFUSED: o PC respondeu, mas nada escuta na porta (PocketKey fechado ou pausado).
        if (error instanceof java.net.ConnectException && (detail.contains("ECONNREFUSED") || detail.contains("refused")))
            return T("PcRefused", address);
        return T("PcNoAnswer", address);
    }

    /** Problema do lado do celular: fora do Wi-Fi ou num Wi-Fi de outra faixa. Null quando não dá para afirmar. */
    private String networkProblem(String address) {
        try {
            // Tailscale e CGNAT (100.64/10) chegam ao PC por túnel, de qualquer rede.
            if (address.startsWith("100.")) return null;
            android.net.ConnectivityManager manager = getSystemService(android.net.ConnectivityManager.class);
            if (manager == null) return null;
            android.net.Network active = manager.getActiveNetwork();
            android.net.NetworkCapabilities capabilities = active == null ? null : manager.getNetworkCapabilities(active);
            if (capabilities != null && capabilities.hasTransport(android.net.NetworkCapabilities.TRANSPORT_VPN)) return null;
            if (capabilities == null || !(capabilities.hasTransport(android.net.NetworkCapabilities.TRANSPORT_WIFI)
                    || capabilities.hasTransport(android.net.NetworkCapabilities.TRANSPORT_ETHERNET))) return T("NoWifi");
            android.net.LinkProperties link = manager.getLinkProperties(active);
            if (link == null) return null;
            byte[] pc = java.net.InetAddress.getByName(address).getAddress();
            String phone = null;
            for (android.net.LinkAddress item : link.getLinkAddresses()) {
                if (!(item.getAddress() instanceof java.net.Inet4Address)) continue;
                if (sameSubnet(item.getAddress().getAddress(), pc, item.getPrefixLength())) return null;
                phone = item.getAddress().getHostAddress();
            }
            return phone == null ? null : T("OtherNetwork", phone, address);
        } catch (Exception error) {
            return null;
        }
    }

    private static boolean sameSubnet(byte[] a, byte[] b, int prefix) {
        for (int bit = 0; bit < Math.min(prefix, 32); bit++) {
            int mask = 0x80 >> (bit % 8);
            if ((a[bit / 8] & mask) != (b[bit / 8] & mask)) return false;
        }
        return true;
    }

    private void showWaitingForApproval(String confirmationCode) {
        screen(T("WaitingConfirmation"), true);
        addFlexibleSpace();
        layout.removeView(status);
        PairingPulse devices = new PairingPulse(this, true);
        layout.addView(devices, new LinearLayout.LayoutParams(-1, dp(58)));
        layout.addView(status);
        status.setTextColor(PocketStyle.TEXT);
        status.setTextSize(30);
        status.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        status.setGravity(Gravity.CENTER);
        status.setPadding(0, dp(24), 0, dp(24));

        TextView code = new TextView(this);
        code.setText(confirmationCode);
        code.setTextSize(58);
        // Tabular digits keep the four positions aligned for comparison, without the narrow monospace look.
        code.setTypeface(Typeface.create("sans-serif", Typeface.BOLD));
        code.setFontFeatureSettings("tnum");
        code.setLetterSpacing(0.14f);
        code.setIncludeFontPadding(false);
        code.setTextColor(PocketStyle.TEXT);
        code.setGravity(Gravity.CENTER);
        code.setMinHeight(dp(95));
        code.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        code.setContentDescription(T("CodeDescription", confirmationCode.replaceAll("(.)", "$1 ").trim()));
        code.setTextDirection(View.TEXT_DIRECTION_LTR);
        layout.addView(code, new LinearLayout.LayoutParams(-1, -2));

        TextView instructions = new TextView(this);
        instructions.setText(T("ConfirmOnWindows"));
        instructions.setTextSize(16);
        instructions.setTextColor(PocketStyle.MUTED);
        instructions.setGravity(Gravity.CENTER);
        instructions.setPadding(0, dp(16), 0, dp(4));
        layout.addView(instructions);
        // O PC recusa sozinho depois de 25 s; a contagem diz quanto tempo resta para ir até ele.
        TextView countdown = new TextView(this);
        countdown.setTextSize(15);
        countdown.setTextColor(PocketStyle.MUTED);
        countdown.setGravity(Gravity.CENTER);
        countdown.setPadding(0, 0, 0, dp(16));
        layout.addView(countdown);
        long deadline = android.os.SystemClock.uptimeMillis() + 25_000;
        LinearLayout owner = layout;
        Runnable tick = new Runnable() {
            @Override public void run() {
                if (layout != owner) return;
                int seconds = (int) Math.max(0, Math.ceil((deadline - android.os.SystemClock.uptimeMillis()) / 1000.0));
                countdown.setText(T("ApprovalTimeLeft", seconds));
                if (seconds > 0) idle.postDelayed(this, 1000);
            }
        };
        tick.run();
        addFlexibleSpace();
    }

    private void showKeyboard() {
        screen(T("ConnectedToPc"), true);
        android.graphics.drawable.GradientDrawable dot = PocketStyle.panel(this, PocketStyle.MINT, 0);
        dot.setBounds(0, 0, dp(12), dp(12));
        status.setCompoundDrawablesRelative(dot, null, null, null);
        // Back leaves the app without hanging up: the session survives a short trip elsewhere.
        onBack = () -> moveTaskToBack(true);
        status.setCompoundDrawablePadding(dp(10));
        LinearLayout modes = new LinearLayout(this);
        modes.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        modes.setPadding(dp(1), dp(1), dp(1), dp(1));
        for (boolean review : new boolean[] {false, true}) {
            String label = review ? T("Review") : T("Live");
            Button mode = review == reviewMode ? button(label, () -> changeMode(review), true)
                    : button(label, () -> changeMode(review));
            if (review != reviewMode) mode.setBackgroundTintList(android.content.res.ColorStateList.valueOf(PocketStyle.SURFACE));
            mode.setSelected(review == reviewMode);
            modes.addView(mode, new LinearLayout.LayoutParams(0, -2, 1));
        }
        layout.addView(modes);
        editor = reviewMode ? new EditText(this) : liveEditor();
        editor.setId(View.generateViewId());
        editor.setTextColor(PocketStyle.TEXT);
        editor.setHintTextColor(PocketStyle.MUTED);
        editor.setHint(passwordMode ? T("PasswordHint") : reviewMode ? T("ReviewHint") : T("LiveHint"));
        // Modo senha: o texto aparece como pontos e o teclado do celular não sugere nem guarda nada.
        editor.setInputType(passwordMode
                ? android.text.InputType.TYPE_CLASS_TEXT | android.text.InputType.TYPE_TEXT_VARIATION_PASSWORD
                : android.text.InputType.TYPE_CLASS_TEXT |
                android.text.InputType.TYPE_TEXT_FLAG_MULTI_LINE | android.text.InputType.TYPE_TEXT_FLAG_CAP_SENTENCES);
        // O que se digita para o PC (muitas vezes uma senha) não deve alimentar o dicionário do teclado do celular,
        // e o preenchimento automático não pode inserir texto que iria direto para o PC. Sugestões continuam.
        editor.setImeOptions(android.view.inputmethod.EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING);
        if (android.os.Build.VERSION.SDK_INT >= 26) editor.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        editor.setGravity(Gravity.TOP | Gravity.START);
        LinearLayout field = new LinearLayout(this);
        field.setOrientation(LinearLayout.VERTICAL);
        field.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        editor.setBackgroundColor(android.graphics.Color.TRANSPARENT);
        editor.setPadding(dp(12), dp(12), dp(12), dp(12));
        editor.setMinHeight(dp(84));
        editor.setMaxLines(4);
        TextView fieldLabel = new TextView(this);
        fieldLabel.setText(passwordMode ? T("PasswordField") : reviewMode ? T("Draft") : T("LiveTyping"));
        fieldLabel.setTextColor(PocketStyle.MUTED);
        fieldLabel.setTextSize(14);
        fieldLabel.setPadding(dp(12), dp(10), dp(12), 0);
        fieldLabel.setLabelFor(editor.getId());
        field.addView(fieldLabel);
        field.addView(editor);
        LinearLayout.LayoutParams fieldSpace = new LinearLayout.LayoutParams(-1, -2);
        fieldSpace.topMargin = dp(12);
        layout.addView(field, fieldSpace);
        if (reviewMode) configureReview();
        else configureLiveEditing();
        if (connection != null && connection.supportsShortcuts())
            layout.addView(PocketStyle.centerIcon(PocketStyle.icon(button(T("PcKeys"), this::showRemoteKeys), "keyboard", false)));
        layout.addView(PocketStyle.alignStart(PocketStyle.icon(quietButton(
                passwordMode ? T("LeavePasswordMode") : T("PasswordMode"), this::togglePasswordMode), "lock", false)));
        layout.addView(quietButton(T("Disconnect"), this::disconnect));
    }

    private void togglePasswordMode() {
        if (draft.sending()) return;
        passwordMode = !passwordMode;
        // O que foi digitado como senha não fica visível ao sair do modo.
        if (!passwordMode && reviewMode) draft.edit("");
        resetLiveContext();
        showKeyboard();
    }

    private void changeMode(boolean review) {
        if (draft.sending() || reviewMode == review) return;
        reviewMode = review;
        showKeyboard();
    }

    private EditText liveEditor() {
        return new EditText(this) {
            @Override protected void onSelectionChanged(int start, int end) {
                super.onSelectionChanged(start, end);
                if (getText() != null && (start != length() || end != length())) setSelection(length());
            }
        };
    }

    private void configureLiveEditing() {
        editor.addTextChangedListener(new TextWatcher() {
            private String previous;
            @Override public void beforeTextChanged(CharSequence text, int start, int count, int after) {
                previous = text.toString();
            }
            @Override public void onTextChanged(CharSequence text, int start, int before, int count) { }
            @Override public void afterTextChanged(Editable text) {
                if (resettingLive) return;
                LiveTextEdit edit = LiveTextEdit.between(previous, text.toString());
                if (edit.backspaces != 0 || !edit.insertion.isEmpty()) enqueue(edit.backspaces, edit.insertion);
            }
        });
        Button enter = button(T("Enter"), () -> editor.append("\n"));
        Button erase = button(T("Erase"), () -> {
            Editable text = editor.getText();
            if (text.length() == 0) enqueue(1, "");
            else text.delete(LiveTextEdit.lastStart(text), text.length());
        });
        addActions(PocketStyle.icon(enter, "enter", true), PocketStyle.icon(erase, "erase", true),
                PocketStyle.icon(button(T("NewField"), this::resetLiveContext), "plus", true));
    }

    private void resetLiveContext() {
        if (reviewMode || editor == null) return;
        resettingLive = true;
        try {
            editor.clearComposingText();
            editor.setText("");
            if (editor.hasFocus()) getSystemService(InputMethodManager.class).restartInput(editor);
        }
        finally { resettingLive = false; }
    }

    private void configureReview() {
        editor.setText(draft.text());
        editor.addTextChangedListener(new TextWatcher() {
            @Override public void beforeTextChanged(CharSequence text, int start, int count, int after) { }
            @Override public void onTextChanged(CharSequence text, int start, int before, int count) { }
            @Override public void afterTextChanged(Editable text) { draft.edit(text.toString()); }
        });
        Button sendButton = button(T("SendToPc"), () -> { }, true);
        sendButton.setOnClickListener(view -> submitDraft(sendButton));
        layout.addView(sendButton);
    }

    private void submitDraft(Button sendButton) {
        Connection target = connection;
        if (!paired || target == null || draft.sending()) return;
        ReviewDraft.Submission submission = draft.prepare();
        if (submission == null) {
            status.setText(draft.text().isEmpty() ? T("WriteFirst") : T("TooLong"));
            return;
        }
        sendButton.setEnabled(false);
        editor.setEnabled(false);
        status.setText(T("Sending"));
        network.execute(() -> {
            if (connection != target) return;
            int reply;
            try {
                reply = target.deliver(0, submission.text);
            } catch (Exception error) {
                failed(target, T("DeliveryUnconfirmed"));
                return;
            }
            boolean accepted = reply == Connection.DELIVERED;
            runOnUiThread(() -> {
                if (connection != target) return;
                draft.complete(submission, accepted);
                editor.setEnabled(true);
                sendButton.setEnabled(true);
                if (accepted) editor.setText("");
                status.setText(accepted ? T("TextSent") : reply == Connection.ELEVATED_WINDOW ? T("ElevatedWindow") : reply == Connection.WINDOWS_LOCKED ? T("PcLocked") : T("PartialSend"));
                status.setTextColor(accepted ? PocketStyle.MUTED : PocketStyle.ALERT);
            });
        });
    }

    private void showRemoteKeys() {
        Dialog sheet = new Dialog(this);
        keysSheet = sheet;
        LinearLayout panel = new LinearLayout(this);
        panel.setOrientation(LinearLayout.VERTICAL);
        panel.setPadding(dp(20), dp(18), dp(20), dp(20));
        panel.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        panel.setLayoutDirection(AppLanguage.direction());
        View grip = new View(this);
        grip.setBackground(PocketStyle.panel(this, PocketStyle.BORDER, 0));
        LinearLayout.LayoutParams gripSpace = new LinearLayout.LayoutParams(dp(42), dp(5));
        gripSpace.gravity = Gravity.CENTER_HORIZONTAL;
        gripSpace.bottomMargin = dp(10);
        panel.addView(grip, gripSpace);
        LinearLayout header = new LinearLayout(this);
        header.setGravity(Gravity.CENTER_VERTICAL);
        header.addView(PocketStyle.title(this, T("PcKeys"), true, 20), new LinearLayout.LayoutParams(0, -2, 1));
        Button close = PocketStyle.icon(button("", sheet::dismiss), "close", false);
        PocketStyle.plain(close);
        close.setCompoundDrawablePadding(0);
        close.setPaddingRelative(dp(13), 0, 0, 0);
        close.setContentDescription(T("ClosePcKeys"));
        header.addView(close, new LinearLayout.LayoutParams(dp(48), dp(48)));
        panel.addView(header);
        addShortcutGroup(sheet, panel, T("Navigation"), true, RemoteKey.UP, RemoteKey.DOWN, RemoteKey.LEFT, RemoteKey.RIGHT,
                RemoteKey.HOME, RemoteKey.END, RemoteKey.TAB, RemoteKey.SHIFT_TAB, RemoteKey.ESC);
        if (connection != null && connection.supportsEditingShortcuts())
            addShortcutGroup(sheet, panel, T("Editing"), false, RemoteKey.CTRL_C, RemoteKey.CTRL_X, RemoteKey.CTRL_V, RemoteKey.CTRL_Z, RemoteKey.CTRL_Y, RemoteKey.DELETE, RemoteKey.CTRL_A);
        else addShortcutGroup(sheet, panel, T("Editing"), false, RemoteKey.CTRL_C, RemoteKey.CTRL_V, RemoteKey.CTRL_Z, RemoteKey.DELETE, RemoteKey.CTRL_A);
        Button back = PocketStyle.centerIcon(PocketStyle.icon(button(T("Back"), sheet::dismiss), "back", false));
        ((LinearLayout.LayoutParams) back.getLayoutParams()).topMargin = dp(16);
        panel.addView(back);
        ScrollView scroll = new ScrollView(this);
        scroll.addView(panel);
        sheet.setContentView(scroll);
        sheet.show();
        if (sheet.getWindow() != null) {
            sheet.getWindow().setBackgroundDrawable(new ColorDrawable(android.graphics.Color.TRANSPARENT));
            sheet.getWindow().setLayout(-1, -2);
            sheet.getWindow().setGravity(Gravity.BOTTOM);
        }
    }

    private void addShortcutGroup(Dialog sheet, LinearLayout panel, String title, boolean navigation, RemoteKey... keys) {
        TextView group = new TextView(this);
        group.setText(title);
        group.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        group.setTextColor(PocketStyle.MUTED);
        group.setPadding(0, dp(14), 0, 0);
        panel.addView(group);
        int available = getResources().getConfiguration().screenWidthDp - 40;
        // Arrows, Home and End share one row and the five edit commands another on common phone widths.
        int columns = Math.max(1, Math.min(6, (int)(available / ((navigation ? 56 : 66)
                * getResources().getConfiguration().fontScale))));
        for (int i = 0; i < keys.length; i += columns) {
            LinearLayout row = new LinearLayout(this);
            for (int j = i; j < Math.min(i + columns, keys.length); j++) {
                LinearLayout.LayoutParams cell = new LinearLayout.LayoutParams(0, -1, 1);
                cell.topMargin = dp(6);
                if (j > i) cell.setMarginStart(dp(4));
                row.addView(shortcutButton(sheet, keys[j]), cell);
            }
            panel.addView(row);
        }
    }

    private Button shortcutButton(Dialog sheet, RemoteKey key) {
        // Navigation keys are pressed in runs (down, down, down), so the sheet stays open for them;
        // edit commands end the detour and return to typing.
        boolean repeatable = key == RemoteKey.UP || key == RemoteKey.DOWN || key == RemoteKey.LEFT || key == RemoteKey.RIGHT
                || key == RemoteKey.HOME || key == RemoteKey.END || key == RemoteKey.TAB || key == RemoteKey.SHIFT_TAB
                || key == RemoteKey.DELETE;
        Button[] self = new Button[1];
        String label = key.label();
        Button control = button(label, () -> {
            self[0].performHapticFeedback(android.view.HapticFeedbackConstants.KEYBOARD_TAP);
            if (!repeatable) sheet.dismiss();
            sendShortcut(key);
        });
        self[0] = control;
        control.setContentDescription(label);
        control.setPadding(dp(3), dp(8), dp(3), dp(8));
        control.setTextSize(13);
        switch (key) {
            case UP: arrow(control, "arrow_up"); break;
            case DOWN: arrow(control, "arrow_down"); break;
            case LEFT: arrow(control, "arrow_left"); break;
            case RIGHT: arrow(control, "arrow_right"); break;
            case CTRL_C: control.setText(T("Copy")); PocketStyle.icon(control, "copy", true); break;
            case CTRL_V: control.setText(T("Paste")); PocketStyle.icon(control, "paste", true); break;
            case CTRL_Z: control.setText(T("Undo")); PocketStyle.icon(control, "undo", true); break;
            case CTRL_X: control.setText(T("Cut")); PocketStyle.icon(control, "cut", true); break;
            case CTRL_Y: control.setText(T("Redo")); PocketStyle.icon(control, "redo", true); break;
            case CTRL_A: control.setText(T("SelectAll")); break;
            default: break;
        }
        return control;
    }

    /** Icon-only arrow key; the spoken name stays in the content description. */
    private void arrow(Button control, String icon) {
        control.setText("");
        PocketStyle.icon(control, icon, false);
        control.setCompoundDrawablePadding(0);
        PocketStyle.centerIcon(control);
    }

    private void sendShortcut(RemoteKey key) {
        Connection target = connection;
        if (!paired || target == null || !target.supportsShortcuts()) return;
        if (!target.tryQueueEdit()) {
            failed(target, T("TooManyKeys"));
            return;
        }
        resetLiveContext();
        network.execute(() -> {
            try { send(target, Connection.SHORTCUT, key.name()); }
            finally { target.finishEdit(); }
        });
    }

    private void enqueue(int removals, String addition) {
        Connection current = connection;
        if (!paired || current == null) return;
        if (removals > 256 || addition.length() > 16384 || !current.tryQueueEdit()) {
            failed(current, T("TypingPaused"));
            return;
        }
        network.execute(() -> {
            try {
                for (int deleted = 0; deleted < removals; deleted++) {
                    if (!send(current, 2, "")) return;
                }
                for (int start = 0; start < addition.length();) {
                    int end = Math.min(start + 2048, addition.length());
                    if (end < addition.length() && Character.isHighSurrogate(addition.charAt(end - 1))) end--;
                    if (!send(current, 0, addition.substring(start, end))) return;
                    start = end;
                }
            } finally { current.finishEdit(); }
        });
    }

    private boolean send(Connection current, int action, String text) {
        if (current != connection) return false;
        try {
            int reply = current.deliver(action, text);
            if (reply == Connection.DELIVERED) {
                if (deliveryWarning && action != 3) clearDeliveryWarning(current);
                return true;
            }
            notDelivered(current, reply);
        } catch (Exception error) {
            lost(current, action == 3 ? T("HeartbeatLost") : T("ConnectionClosed"));
        }
        return false;
    }

    /**
     * O PC recebeu, mas não digitou: janela de administrador em foco ou Ctrl/Alt/Win presos lá. A sessão continua;
     * o campo Ao vivo recomeça vazio para não mostrar texto que o PC não tem.
     */
    private void notDelivered(Connection current, int reply) {
        deliveryWarning = true;
        runOnUiThread(() -> {
            if (connection != current || !paired) return;
            resetLiveContext();
            status.setText(reply == Connection.ELEVATED_WINDOW ? T("ElevatedWindow")
                    : reply == Connection.WINDOWS_LOCKED ? T("PcLocked") : T("TypingRefused"));
            status.setTextColor(PocketStyle.ALERT);
        });
    }

    private void clearDeliveryWarning(Connection current) {
        deliveryWarning = false;
        runOnUiThread(() -> {
            if (connection != current || !paired || editor == null) return;
            status.setText(T("ConnectedToPc"));
            status.setTextColor(PocketStyle.MUTED);
        });
    }

    private void failed(Connection current, String message) { failed(current, message, false); }

    private void failed(Connection current, String message, boolean retry) {
        current.close();
        runOnUiThread(() -> {
            if (connection != current) return;
            connection = null;
            paired = false;
            showProblem(message, retry && remembered != null);
        });
    }

    /**
     * Uma sessão que funcionava caiu. Em segundo plano o Android pode congelar o app e o heartbeat falha; ao voltar,
     * a sessão é refeita uma vez sozinha em vez de mostrar um erro que a pessoa resolveria com um toque.
     */
    private void lost(Connection current, String message) {
        current.close();
        runOnUiThread(() -> {
            if (connection != current) return;
            connection = null;
            paired = false;
            TrustedPc pc = remembered;
            boolean justReturned = visible && android.os.SystemClock.uptimeMillis() - shownAt < 4000;
            if (pc != null && !visible) {
                resumeOnReturn = true;
                showProblem(message, true);
            } else if (pc != null && justReturned && !autoReconnected) {
                autoReconnected = true;
                connect(null, pc);
            } else showProblem(message, pc != null);
        });
    }

    private void disconnect() {
        resumeOnReturn = false;
        closeConnection();
        showHome(remembered == null ? T("ScanToConnect") : T("PhoneDisconnected"));
    }

    private void closeConnection() {
        Connection current = connection;
        connection = null;
        paired = false;
        if (current != null) current.close();
    }

    @Override protected void onPause() {
        stopCamera();
        super.onPause();
    }

    @Override protected void onResume() {
        super.onResume();
        if (preview != null && preview.getHolder().getSurface().isValid()) startCamera(preview.getHolder());
    }

    @Override protected void onStart() {
        super.onStart();
        idle.removeCallbacks(backgroundTimeout);
        visible = true;
        shownAt = android.os.SystemClock.uptimeMillis();
        autoReconnected = false;
        if (resumeOnReturn && remembered != null && connection == null && preview == null) {
            resumeOnReturn = false;
            autoReconnected = true;
            connect(null, remembered);
        }
    }

    @Override protected void onStop() {
        visible = false;
        // A quick trip to another app (copying a password, reading a message) keeps the session;
        // a longer absence still closes it, so a forgotten phone does not stay connected.
        if (connection != null) idle.postDelayed(backgroundTimeout, BACKGROUND_GRACE_MS);
        super.onStop();
    }

    @Override public void onBackPressed() {
        if (onBack != null) onBack.run();
        else super.onBackPressed();
    }

    @Override protected void onDestroy() {
        idle.removeCallbacks(backgroundTimeout);
        if (keysSheet != null) { keysSheet.dismiss(); keysSheet = null; }
        closeConnection();
        network.shutdownNow();
        qrWorker.shutdownNow();
        super.onDestroy();
    }

    private int dp(int size) { return Math.round(size * getResources().getDisplayMetrics().density); }
}
