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

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        getWindow().setStatusBarColor(PocketStyle.INK);
        getWindow().setNavigationBarColor(PocketStyle.INK);
        trustStore = new TrustedPcStore(this);
        try {
            remembered = trustStore.load();
            showHome(remembered == null ? "Abra o PocketKey no PC e conecte os dois à mesma rede." : "");
        } catch (Exception error) {
            showHome("O pareamento salvo está indisponível. Escaneie um novo QR code.");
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
        layout = new LinearLayout(this);
        layout.setOrientation(LinearLayout.VERTICAL);
        layout.setPadding(dp(24), dp(18), dp(24), dp(16));
        layout.setBackgroundColor(PocketStyle.INK);
        layout.setFocusableInTouchMode(true);
        layout.setOnApplyWindowInsetsListener((view, insets) -> {
            view.setPadding(dp(24) + insets.getSystemWindowInsetLeft(),
                    dp(18) + insets.getSystemWindowInsetTop(),
                    dp(24) + insets.getSystemWindowInsetRight(),
                    Math.max(dp(16), insets.getSystemWindowInsetBottom()));
            return insets.consumeSystemWindowInsets();
        });
        layout.addView(PocketStyle.title(this, PocketStyle.NAME, true));
        status = new TextView(this);
        status.setText(detail);
        status.setTextColor(PocketStyle.MUTED);
        status.setTextSize(16);
        status.setPadding(0, dp(8), 0, dp(12));
        status.setAccessibilityLiveRegion(TextView.ACCESSIBILITY_LIVE_REGION_POLITE);
        layout.addView(status);
        if (scrollable) {
            ScrollView scroll = new ScrollView(this);
            scroll.setBackgroundColor(PocketStyle.INK);
            scroll.setFillViewport(true);
            scroll.addView(layout);
            setContentView(scroll);
        } else setContentView(layout);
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

    private void showHome(String message) {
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
            saved.setPadding(dp(16), dp(16), dp(16), dp(16));
            saved.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
            TextView device = new TextView(this);
            device.setText("Meu PC");
            android.graphics.drawable.Drawable monitor = new PocketStyle.Monitor();
            monitor.setBounds(0, 0, dp(38), dp(32));
            device.setCompoundDrawablesRelative(monitor, null, null, null);
            device.setCompoundDrawablePadding(dp(12));
            device.setTextSize(20);
            device.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
            device.setTextColor(PocketStyle.TEXT);
            saved.addView(device);
            TextView ready = new TextView(this);
            ready.setText("Pronto para conectar");
            ready.setTextColor(PocketStyle.MUTED);
            ready.setPadding(dp(50), 0, 0, dp(16));
            saved.addView(ready);
            saved.addView(button("Conectar ao meu PC", () -> connect(null, remembered), true));
            layout.addView(saved);
        }
        layout.addView(PocketStyle.icon(button("Escanear QR code", () -> {
            if (checkSelfPermission(Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) scan();
            else requestPermissions(new String[]{ Manifest.permission.CAMERA }, 1);
        }, remembered == null), "scan", false));
        layout.addView(PocketStyle.icon(quietButton("Colar código de pareamento", this::showPairingCode), "link", false));
        addFlexibleSpace();
        View divider = new View(this);
        divider.setBackgroundColor(PocketStyle.BORDER);
        layout.addView(divider, new LinearLayout.LayoutParams(-1, dp(1)));
        Button updates = PocketStyle.icon(quietButton("Atualizações", () -> startActivity(new Intent(this, UpdateActivity.class))), "settings", false);
        if (remembered != null) addActions(updates, quietButton("Meu PC", this::showSavedPc));
        else layout.addView(updates);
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
        else status.setText("Para parear sem a câmera, use Colar código de pareamento.");
    }

    private void scan() {
        screen("Mantenha o QR inteiro visível. Se necessário, aumente o brilho da tela do PC.");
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
        layout.addView(scanner, new LinearLayout.LayoutParams(-1, 0, 1));
        layout.addView(button("Colar código de pareamento", this::showPairingCode));
        layout.addView(button("Cancelar", () -> showHome("Escaneie o QR code para conectar.")));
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
            camera.setParameters(settings);
            camera.setDisplayOrientation(90);
            camera.setPreviewDisplay(holder);
            camera.startPreview();
            Camera.Size size = camera.getParameters().getPreviewSize();
            requestQrFrame(camera, size.width, size.height);
        } catch (Exception error) {
            showHome("A câmera está indisponível. Você pode colar o código de pareamento do Windows.");
        }
    }

    private void requestQrFrame(Camera source, int width, int height) {
        if (camera != source || qrWorker.isShutdown()) return;
        source.setOneShotPreviewCallback((bytes, current) -> {
            if (camera != current || qrWorker.isShutdown()) return;
            qrWorker.execute(() -> {
                String code = QrFrameDecoder.decode(bytes, width, height);
                runOnUiThread(() -> {
                    if (camera != current) return;
                    if (code == null || !startPairingFromCode(code)) {
                        try { requestQrFrame(current, width, height); }
                        catch (RuntimeException error) { showHome("A câmera parou. Tente colar o código de pareamento."); }
                    }
                });
            });
        });
    }

    private void showPairingCode() {
        stopCamera();
        preview = null;
        screen("No PC, gere o QR e toque em Copiar código. Transfira o código completo para este celular.", true);
        EditText code = new EditText(this);
        code.setHint("Código de pareamento");
        code.setTextColor(Color.WHITE);
        code.setHintTextColor(0xffadbfbf);
        code.setInputType(android.text.InputType.TYPE_CLASS_TEXT | android.text.InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        code.setFilters(new InputFilter[]{new InputFilter.LengthFilter(180)});
        if (android.os.Build.VERSION.SDK_INT >= 26) code.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        layout.addView(code);
        layout.addView(button("Conectar com este código", () -> {
            getSystemService(InputMethodManager.class).hideSoftInputFromWindow(code.getWindowToken(), 0);
            if (startPairingFromCode(code.getText().toString().trim())) code.setText("");
        }));
        layout.addView(button("Cancelar", () -> showHome("Escaneie o QR code ou cole o código para conectar.")));
    }

    private boolean startPairingFromCode(String code) {
        try {
            Connection.Invitation invitation = new Connection.Invitation(code);
            connect(invitation, invitation.modern ? TrustedPc.create(invitation) : null);
            return true;
        } catch (IllegalArgumentException error) {
            status.setText("Use o código completo mostrado pelo PocketKey no PC.");
            return false;
        }
    }

    private void stopCamera() {
        if (camera == null) return;
        camera.setPreviewCallback(null);
        camera.release();
        camera = null;
    }

    private void forgetPc() {
        screen("Removendo o pareamento deste celular…");
        network.execute(() -> {
            try {
                trustStore.forget();
                runOnUiThread(() -> {
                    remembered = null;
                    showHome("PC esquecido neste celular. Para revogar o acesso, remova o celular no Windows.");
                });
            } catch (Exception error) {
                runOnUiThread(() -> showHome("Não foi possível apagar o pareamento. Tente novamente."));
            }
        });
    }

    private void showSavedPc() {
        TrustedPc device = remembered;
        if (device == null) return;
        new AlertDialog.Builder(this).setTitle("Meu PC")
                .setMessage("Endereço salvo: " + device.address)
                .setNegativeButton("Voltar", null)
                .setNeutralButton("Esquecer PC", (dialog, index) -> new AlertDialog.Builder(this)
                        .setTitle("Esquecer este PC?")
                        .setMessage("Você vai precisar parear de novo para voltar a digitar nesse PC.")
                        .setNegativeButton("Cancelar", null)
                        .setPositiveButton("Esquecer", (confirmation, choice) -> forgetPc()).show())
                .show();
    }

    private void connect(Connection.Invitation invitation, TrustedPc pc) {
        stopCamera();
        preview = null;
        if (invitation != null && invitation.modern) showWaitingForApproval(pc.confirmationCode());
        else screen("Conectando ao PC…", true);
        Connection pending = new Connection();
        connection = pending;
        layout.addView(button("Cancelar", this::disconnect));
        network.execute(() -> {
            try {
                if (invitation == null) pending.reconnect(pc);
                else pending.pair(invitation, pc);
                boolean saved = invitation != null && invitation.modern && connection == pending;
                if (saved) trustStore.save(pc);
                runOnUiThread(() -> {
                    if (saved) remembered = pc;
                    if (connection == pending) {
                        paired = true;
                        showKeyboard();
                    }
                });
            } catch (IllegalArgumentException | Connection.PairingRejected error) {
                failed(pending, invitation == null
                        ? "O Windows não autorizou este celular. Gere um QR code para parear de novo."
                        : "O convite foi recusado, usado ou expirou. Gere um novo código no Windows.");
            } catch (SSLHandshakeException error) {
                failed(pending, "Não foi possível confirmar a identidade do PC. Gere um novo QR code.");
            } catch (Exception error) {
                failed(pending, invitation == null
                        ? "PC indisponível. Confira se o receptor está ativo. Se o endereço mudou, use um QR code."
                        : "Não foi possível concluir o pareamento. Confira a rede e tente com um QR code novo.");
            }
        });
    }

    private void showWaitingForApproval(String confirmationCode) {
        screen("Aguardando confirmação", true);
        addFlexibleSpace();
        layout.removeView(status);
        PairingPulse devices = new PairingPulse(this, true);
        layout.addView(devices, new LinearLayout.LayoutParams(-1, dp(58)));
        layout.addView(status);
        status.setTextColor(PocketStyle.TEXT);
        status.setTextSize(30);
        status.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        status.setGravity(Gravity.CENTER);
        status.setPadding(0, dp(24), 0, 0);
        layout.addView(new PairingPulse(this), new LinearLayout.LayoutParams(-1, dp(48)));

        TextView code = new TextView(this);
        code.setText(confirmationCode);
        code.setTextSize(58);
        code.setTypeface(Typeface.MONOSPACE, Typeface.BOLD);
        code.setTextColor(PocketStyle.TEXT);
        code.setGravity(Gravity.CENTER);
        code.setMinHeight(dp(95));
        code.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        code.setContentDescription("Código: " + confirmationCode.replaceAll("(.)", "$1 ").trim());
        layout.addView(code, new LinearLayout.LayoutParams(-1, -2));

        TextView instructions = new TextView(this);
        instructions.setText("Confirme este código no Windows.");
        instructions.setTextSize(16);
        instructions.setTextColor(PocketStyle.MUTED);
        instructions.setGravity(Gravity.CENTER);
        instructions.setPadding(0, dp(16), 0, dp(16));
        layout.addView(instructions);
        addFlexibleSpace();
    }

    private void showKeyboard() {
        screen("Conectado ao PC", true);
        android.graphics.drawable.GradientDrawable dot = PocketStyle.panel(this, PocketStyle.MINT, 0);
        dot.setBounds(0, 0, dp(12), dp(12));
        status.setCompoundDrawablesRelative(dot, null, null, null);
        status.setCompoundDrawablePadding(dp(10));
        LinearLayout modes = new LinearLayout(this);
        modes.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        modes.setPadding(dp(1), dp(1), dp(1), dp(1));
        for (boolean review : new boolean[] {false, true}) {
            String label = review ? "Revisar" : "Ao vivo";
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
        editor.setHint(reviewMode ? "Escreva, cole ou dite um texto" : "Toque aqui e digite");
        editor.setInputType(android.text.InputType.TYPE_CLASS_TEXT |
                android.text.InputType.TYPE_TEXT_FLAG_MULTI_LINE | android.text.InputType.TYPE_TEXT_FLAG_CAP_SENTENCES);
        editor.setGravity(Gravity.TOP | Gravity.START);
        LinearLayout field = new LinearLayout(this);
        field.setOrientation(LinearLayout.VERTICAL);
        field.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        editor.setBackgroundColor(android.graphics.Color.TRANSPARENT);
        editor.setPadding(dp(12), dp(12), dp(12), dp(12));
        editor.setMinHeight(dp(84));
        editor.setMaxLines(4);
        TextView fieldLabel = new TextView(this);
        fieldLabel.setText(reviewMode ? "Rascunho" : "Digitação ao vivo");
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
        if (connection != null && connection.supportsShortcuts()) layout.addView(PocketStyle.icon(button("Teclas do PC", this::showRemoteKeys), "keyboard", false));
        layout.addView(quietButton("Desconectar", this::disconnect));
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
        Button enter = button("Enter", () -> editor.append("\n"));
        Button erase = button("Apagar", () -> {
            Editable text = editor.getText();
            if (text.length() == 0) enqueue(1, "");
            else text.delete(Character.offsetByCodePoints(text, text.length(), -1), text.length());
        });
        addActions(PocketStyle.icon(enter, "enter", true), PocketStyle.icon(erase, "erase", true),
                PocketStyle.icon(button("Novo campo", this::resetLiveContext), "plus", true));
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
        Button sendButton = button("Enviar ao PC", () -> { }, true);
        sendButton.setOnClickListener(view -> submitDraft(sendButton));
        layout.addView(sendButton);
    }

    private void submitDraft(Button sendButton) {
        Connection target = connection;
        if (!paired || target == null || draft.sending()) return;
        ReviewDraft.Submission submission = draft.prepare();
        if (submission == null) {
            status.setText(draft.text().isEmpty() ? "Escreva um texto antes de enviar."
                    : "Envie até 4 KiB de texto por vez. Remova caracteres de controle do rascunho.");
            return;
        }
        sendButton.setEnabled(false);
        editor.setEnabled(false);
        status.setText("Enviando…");
        network.execute(() -> {
            if (connection != target) return;
            boolean accepted;
            try {
                accepted = target.send(0, submission.text);
            } catch (Exception error) {
                failed(target, "Entrega não confirmada. Confira o PC antes de reenviar. O rascunho foi mantido.");
                return;
            }
            runOnUiThread(() -> {
                if (connection != target) return;
                draft.complete(submission, accepted);
                editor.setEnabled(true);
                sendButton.setEnabled(true);
                if (accepted) editor.setText("");
                status.setText(accepted ? "Texto enviado." : "O Windows recusou ou aceitou apenas parte do texto. Confira o PC.");
            });
        });
    }

    private void showRemoteKeys() {
        Dialog sheet = new Dialog(this);
        LinearLayout panel = new LinearLayout(this);
        panel.setOrientation(LinearLayout.VERTICAL);
        panel.setPadding(dp(20), dp(18), dp(20), dp(20));
        panel.setBackground(PocketStyle.panel(this, PocketStyle.SURFACE, PocketStyle.BORDER));
        View grip = new View(this);
        grip.setBackground(PocketStyle.panel(this, PocketStyle.BORDER, 0));
        LinearLayout.LayoutParams gripSpace = new LinearLayout.LayoutParams(dp(42), dp(5));
        gripSpace.gravity = Gravity.CENTER_HORIZONTAL;
        gripSpace.bottomMargin = dp(10);
        panel.addView(grip, gripSpace);
        LinearLayout header = new LinearLayout(this);
        header.setGravity(Gravity.CENTER_VERTICAL);
        header.addView(PocketStyle.title(this, "Teclas do PC", true), new LinearLayout.LayoutParams(0, -2, 1));
        Button close = PocketStyle.icon(quietButton("", sheet::dismiss), "close", false);
        close.setContentDescription("Fechar teclas do PC");
        header.addView(close, new LinearLayout.LayoutParams(dp(48), dp(48)));
        panel.addView(header);
        addShortcutGroup(sheet, panel, "Navegação", RemoteKey.UP, RemoteKey.DOWN, RemoteKey.LEFT, RemoteKey.RIGHT,
                RemoteKey.HOME, RemoteKey.END, RemoteKey.TAB, RemoteKey.SHIFT_TAB, RemoteKey.ESC);
        if (connection != null && connection.supportsEditingShortcuts())
            addShortcutGroup(sheet, panel, "Edição", RemoteKey.CTRL_C, RemoteKey.CTRL_X, RemoteKey.CTRL_V, RemoteKey.CTRL_Z, RemoteKey.CTRL_Y, RemoteKey.DELETE, RemoteKey.CTRL_A);
        else addShortcutGroup(sheet, panel, "Edição", RemoteKey.CTRL_C, RemoteKey.CTRL_V, RemoteKey.CTRL_Z, RemoteKey.DELETE, RemoteKey.CTRL_A);
        panel.addView(PocketStyle.icon(button("Voltar", sheet::dismiss), "back", false));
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

    private void addShortcutGroup(Dialog sheet, LinearLayout panel, String title, RemoteKey... keys) {
        TextView group = new TextView(this);
        group.setText(title);
        group.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        group.setTextColor(PocketStyle.MUTED);
        group.setPadding(0, dp(14), 0, 0);
        panel.addView(group);
        int available = getResources().getConfiguration().screenWidthDp - 40;
        int columns = Math.max(1, Math.min(6, (int)(available / ((title.equals("Navegação") ? 62 : 82)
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
        Button control = button(key.label, () -> {
            sheet.dismiss();
            sendShortcut(key);
        });
        control.setContentDescription(key.label);
        control.setPadding(dp(3), dp(6), dp(3), dp(6));
        control.setTextSize(14);
        switch (key) {
            case UP: control.setText("↑"); break;
            case DOWN: control.setText("↓"); break;
            case LEFT: control.setText("←"); break;
            case RIGHT: control.setText("→"); break;
            case CTRL_C: control.setText("Copiar"); PocketStyle.icon(control, "copy", true); break;
            case CTRL_V: control.setText("Colar"); PocketStyle.icon(control, "paste", true); break;
            case CTRL_Z: control.setText("Desfazer"); PocketStyle.icon(control, "undo", true); break;
            case CTRL_X: control.setText("Recortar"); PocketStyle.icon(control, "cut", true); break;
            case CTRL_Y: control.setText("Refazer"); PocketStyle.icon(control, "redo", true); break;
            case CTRL_A: control.setText("Selecionar tudo"); break;
            default: break;
        }
        return control;
    }

    private void sendShortcut(RemoteKey key) {
        Connection target = connection;
        if (!paired || target == null || !target.supportsShortcuts()) return;
        if (!target.tryQueueEdit()) {
            failed(target, "Fila de teclas cheia. Confira o PC antes de reconectar.");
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
            failed(current, "A digitação foi pausada. Confira o texto no PC antes de reconectar.");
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
            if (current.send(action, text)) return true;
            failed(current, "O Windows recusou a digitação. Abra um campo comum e reconecte.");
        } catch (Exception error) {
            failed(current, action == 3 ? "Conexão com o PC encerrada. Reconecte se o receptor estiver ativo."
                    : "Conexão encerrada. Confira se o texto chegou ao PC antes de reconectar.");
        }
        return false;
    }

    private void failed(Connection current, String message) {
        current.close();
        runOnUiThread(() -> {
            if (connection != current) return;
            connection = null;
            paired = false;
            showHome(message);
        });
    }

    private void disconnect() {
        closeConnection();
        showHome(remembered == null ? "Escaneie o QR code no PC para conectar." : "Celular desconectado do PC.");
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

    @Override protected void onStop() {
        if (connection != null) disconnect();
        super.onStop();
    }

    @Override protected void onDestroy() {
        closeConnection();
        network.shutdownNow();
        qrWorker.shutdownNow();
        super.onDestroy();
    }

    private int dp(int size) { return Math.round(size * getResources().getDisplayMetrics().density); }
}
