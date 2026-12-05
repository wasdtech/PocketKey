package br.com.tecladowifi;

import android.app.Activity;
import android.app.AlertDialog;
import android.app.PendingIntent;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.content.pm.PackageInstaller;
import android.content.pm.PackageManager;
import android.content.pm.Signature;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.security.cert.CertificateFactory;
import java.util.Arrays;
import java.util.HashSet;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

public final class UpdateActivity extends Activity {
    static final String RESULT_ACTION = "br.com.tecladowifi.UPDATE_RESULT";
    private static final int PICK_UPDATE = 21;
    private static final int ALLOW_INSTALL = 22;
    private final ExecutorService worker = Executors.newSingleThreadExecutor();
    private TextView status;
    private Button importFile;
    private Button checkOnline;
    private static final String RELEASES = "https://github.com/wasdtech/PocketKey/releases/";
    private OfflineUpdate ready;

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        getWindow().setStatusBarColor(PocketStyle.INK);
        getWindow().setNavigationBarColor(PocketStyle.INK);
        LinearLayout layout = new LinearLayout(this);
        layout.setOrientation(LinearLayout.VERTICAL);
        layout.setBackgroundColor(PocketStyle.INK);
        layout.setPadding(dp(24), dp(20), dp(24), dp(20));
        layout.setOnApplyWindowInsetsListener((view, insets) -> {
            view.setPadding(dp(24) + insets.getSystemWindowInsetLeft(), dp(20) + insets.getSystemWindowInsetTop(),
                    dp(24) + insets.getSystemWindowInsetRight(), dp(20) + insets.getSystemWindowInsetBottom());
            return insets.consumeSystemWindowInsets();
        });
        layout.addView(PocketStyle.title(this, "Atualizações", true));
        status = new TextView(this);
        try {
            String version = getPackageManager().getPackageInfo(getPackageName(), 0).versionName;
            status.setText("Versão instalada: " + version + ". Escolha um arquivo .twupdate para Android.");
        } catch (PackageManager.NameNotFoundException error) {
            status.setText("Escolha um arquivo .twupdate para Android.");
        }
        status.setTextSize(16);
        status.setTextColor(PocketStyle.MUTED);
        status.setPadding(0, dp(12), 0, dp(12));
        status.setAccessibilityLiveRegion(TextView.ACCESSIBILITY_LIVE_REGION_POLITE);
        layout.addView(status);
        checkOnline = new Button(this);
        checkOnline.setText("Verificar atualizações");
        PocketStyle.button(checkOnline, true);
        checkOnline.setOnClickListener(view -> checkRelease());
        layout.addView(checkOnline);
        importFile = new Button(this);
        importFile.setText("Importar arquivo");
        PocketStyle.button(importFile, false);
        importFile.setOnClickListener(view -> chooseUpdate());
        layout.addView(importFile);
        Button close = new Button(this);
        close.setText("Voltar");
        PocketStyle.button(close, false);
        close.setOnClickListener(view -> finish());
        layout.addView(close);
        ScrollView scroll = new ScrollView(this);
        scroll.setFillViewport(true);
        scroll.setBackgroundColor(PocketStyle.INK);
        scroll.addView(layout);
        setContentView(scroll);
    }

    private void chooseUpdate() {
        Intent picker = new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("*/*").addCategory(Intent.CATEGORY_OPENABLE);
        try { startActivityForResult(picker, PICK_UPDATE); }
        catch (android.content.ActivityNotFoundException unavailable) {
            status.setText("O Android não disponibilizou um seletor de arquivos.");
        }
    }

    @Override protected void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        if (request == ALLOW_INSTALL) {
            if (ready == null) return;
            if (canInstall()) confirm();
            else finishImport("Instalação não autorizada. Você pode importar o arquivo novamente.");
            return;
        }
        if (request != PICK_UPDATE || result != RESULT_OK || data == null || data.getData() == null) return;
        verify(data.getData(), null);
    }

    private static InputStream onlineStream(String address) throws IOException {
        javax.net.ssl.HttpsURLConnection request = (javax.net.ssl.HttpsURLConnection) new java.net.URL(address).openConnection();
        request.setConnectTimeout(15000);
        request.setReadTimeout(15000);
        request.setRequestProperty("User-Agent", "PocketKey");
        try {
            InputStream stream = request.getInputStream();
            return new java.io.FilterInputStream(stream) {
                @Override public void close() throws IOException {
                    try { super.close(); } finally { request.disconnect(); }
                }
            };
        } catch (IOException error) { request.disconnect(); throw error; }
    }

    private void checkRelease() {
        checkOnline.setEnabled(false);
        importFile.setEnabled(false);
        status.setText("Consultando o GitHub…");
        worker.execute(() -> {
            try (InputStream input = onlineStream(RELEASES + "latest/download/version.txt")) {
                StringBuilder text = new StringBuilder();
                int c;
                while ((c = input.read()) != -1 && text.length() < 64) text.append((char)c);
                String version = text.toString().trim();
                if (text.length() >= 64 || !version.matches("[0-9]{1,3}\\.[0-9]{1,3}\\.[0-9]{1,5}"))
                    throw new IOException("Versão inválida.");
                String installed = getPackageManager().getPackageInfo(getPackageName(), 0).versionName;
                boolean newer = versionNumber(version) > versionNumber(installed);
                runOnUiThread(() -> {
                    if (isDestroyed() || isFinishing()) return;
                    if (!newer) { finishImport("Você já usa a versão mais recente."); return; }
                    new AlertDialog.Builder(this).setTitle("Atualização disponível")
                            .setMessage("Baixar a versão " + version + " do PocketKey?")
                            .setPositiveButton("Baixar", (dialog, which) -> verify(null, version))
                            .setNegativeButton("Cancelar", (dialog, which) -> finishImport("Download cancelado."))
                            .setOnCancelListener(dialog -> finishImport("Download cancelado.")).show();
                });
            } catch (Exception error) {
                runOnUiThread(() -> { if (!isDestroyed() && !isFinishing()) finishImport("Não foi possível consultar a versão no GitHub."); });
            }
        });
    }

    private static long versionNumber(String version) {
        String[] parts = version.split("\\.");
        return Long.parseLong(parts[0]) * 100000000L + Long.parseLong(parts[1]) * 100000L
                + (parts.length > 2 ? Long.parseLong(parts[2]) : 0);
    }

    private void verify(Uri document, String version) {
        checkOnline.setEnabled(false);
        importFile.setEnabled(false);
        status.setText(version == null ? "Verificando o pacote de atualização…" : "Baixando e verificando a atualização…");
        worker.execute(() -> {
            OfflineUpdate verified = null;
            try (InputStream input = version == null ? getContentResolver().openInputStream(document)
                         : onlineStream(RELEASES + "download/v" + version + "/PocketKey-Android-" + version + ".twupdate");
                 InputStream certificate = getAssets().open("update-public.cer")) {
                if (input == null) throw new IOException("O Android não conseguiu abrir o arquivo selecionado.");
                PackageInfo installed = getPackageManager().getPackageInfo(getPackageName(), signingFlags());
                verified = OfflineUpdate.verify(input, getCacheDir(),
                        CertificateFactory.getInstance("X.509").generateCertificate(certificate).getPublicKey(), versionCode(installed));
                validateApk(verified, installed);
                if (version != null && !version.equals(verified.version)) throw new IOException("A versão assinada difere da versão anunciada.");
                final OfflineUpdate accepted = verified;
                runOnUiThread(() -> {
                    if (isFinishing() || isDestroyed()) { accepted.installer.delete(); return; }
                    ready = accepted;
                    confirm();
                });
            } catch (Exception error) {
                if (verified != null) verified.installer.delete();
                runOnUiThread(() -> {
                    if (!isFinishing() && !isDestroyed()) finishImport(error instanceof IOException && error.getMessage() != null
                            ? error.getMessage() : "Não foi possível verificar o pacote.");
                });
            }
        });
    }

    private void validateApk(OfflineUpdate update, PackageInfo installed) throws IOException {
        PackageInfo archive = getPackageManager().getPackageArchiveInfo(update.installer.getAbsolutePath(), signingFlags());
        if (archive == null || !getPackageName().equals(archive.packageName) || versionCode(archive) != update.versionCode ||
                !(update.version.equals(archive.versionName) || update.version.equals(archive.versionName + ".0")) ||
                !signers(archive).equals(signers(installed))) {
            throw new IOException("O APK não corresponde ao aplicativo, à versão ou ao certificado instalado.");
        }
    }

    private static int signingFlags() {
        return Build.VERSION.SDK_INT >= 28 ? PackageManager.GET_SIGNING_CERTIFICATES : PackageManager.GET_SIGNATURES;
    }

    private static long versionCode(PackageInfo info) {
        return Build.VERSION.SDK_INT >= 28 ? info.getLongVersionCode() : info.versionCode;
    }

    private static HashSet<Signature> signers(PackageInfo info) throws IOException {
        Signature[] certificates;
        if (Build.VERSION.SDK_INT >= 28) certificates = info.signingInfo == null ? null : info.signingInfo.getApkContentsSigners();
        else certificates = info.signatures;
        if (certificates == null || certificates.length == 0) throw new IOException("Não foi possível identificar o certificado do APK.");
        return new HashSet<>(Arrays.asList(certificates));
    }

    private boolean canInstall() {
        return Build.VERSION.SDK_INT < 26 || getPackageManager().canRequestPackageInstalls();
    }

    private void confirm() {
        if (ready == null) return;
        status.setText("Versão " + ready.version + " verificada.");
        boolean allowed = canInstall();
        new AlertDialog.Builder(this).setTitle("Atualização verificada")
                .setMessage(allowed ? "Abrir a confirmação do Android para instalar a versão " + ready.version + "?"
                        : "Autorize o PocketKey a abrir o instalador do Android e volte para confirmar a atualização.")
                .setNegativeButton("Cancelar", (dialog, button) -> finishImport("Atualização cancelada."))
                .setOnCancelListener(dialog -> finishImport("Atualização cancelada."))
                .setPositiveButton(allowed ? "Instalar" : "Abrir configurações", (dialog, button) -> {
                    if (allowed) installVerified();
                    else {
                        try {
                            startActivityForResult(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                                    Uri.parse("package:" + getPackageName())), ALLOW_INSTALL);
                        } catch (android.content.ActivityNotFoundException error) {
                            finishImport("O Android não disponibilizou a permissão de instalação.");
                        }
                    }
                }).show();
    }

    private void installVerified() {
        OfflineUpdate update = ready;
        ready = null;
        status.setText("Preparando a confirmação do Android…");
        worker.execute(() -> {
            try { install(update.installer); }
            catch (Exception error) {
                runOnUiThread(() -> { if (!isFinishing() && !isDestroyed()) finishImport("Não foi possível abrir o instalador do Android."); });
            } finally { update.installer.delete(); }
        });
    }

    private void install(File apk) throws IOException {
        PackageInstaller installer = getPackageManager().getPackageInstaller();
        PackageInstaller.SessionParams parameters = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
        parameters.setAppPackageName(getPackageName());
        parameters.setSize(apk.length());
        if (Build.VERSION.SDK_INT >= 31) parameters.setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_REQUIRED);
        int id = installer.createSession(parameters);
        boolean committed = false;
        try (PackageInstaller.Session session = installer.openSession(id)) {
            try (InputStream input = new FileInputStream(apk); OutputStream output = session.openWrite("base.apk", 0, apk.length())) {
                byte[] buffer = new byte[8192];
                for (int count; (count = input.read(buffer)) != -1; ) output.write(buffer, 0, count);
                session.fsync(output);
            }
            Intent result = new Intent(this, UpdateInstallReceiver.class).setAction(RESULT_ACTION);
            int flags = PendingIntent.FLAG_UPDATE_CURRENT;
            if (Build.VERSION.SDK_INT >= 31) flags |= PendingIntent.FLAG_MUTABLE;
            session.commit(PendingIntent.getBroadcast(this, id, result, flags).getIntentSender());
            committed = true;
            runOnUiThread(() -> {
                if (!isFinishing() && !isDestroyed()) finishImport("Finalize a atualização na tela do Android.");
            });
        } finally { if (!committed) installer.abandonSession(id); }
    }

    private void finishImport(String message) {
        if (ready != null) ready.installer.delete();
        ready = null;
        status.setText(message);
        importFile.setEnabled(true);
        checkOnline.setEnabled(true);
    }

    @Override protected void onDestroy() {
        if (ready != null) ready.installer.delete();
        worker.shutdownNow();
        super.onDestroy();
    }

    private int dp(int value) { return Math.round(value * getResources().getDisplayMetrics().density); }
}
