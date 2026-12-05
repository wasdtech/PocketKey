package br.com.tecladowifi;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.PublicKey;
import java.security.Signature;
import java.security.interfaces.RSAPublicKey;
import java.util.regex.Pattern;
import java.util.zip.ZipEntry;
import java.util.zip.ZipInputStream;

final class OfflineUpdate {
    private static final int MAX_PACKAGE = 40 * 1024 * 1024;
    private static final int MAX_INSTALLER = 32 * 1024 * 1024;
    private static final Pattern MANIFEST = Pattern.compile("\\Aformat=1\\nproduct=tecladowifi\\nplatform=(windows|android)\\n" +
            "version=([0-9]{1,3}\\.[0-9]{1,3}\\.[0-9]{1,5})\\ncode=([1-9][0-9]{0,8})\\nsize=([1-9][0-9]{0,7})\\n" +
            "sha256=([0-9a-f]{64})\\n\\z");
    final String version;
    final long versionCode;
    final File installer;

    private OfflineUpdate(String version, long versionCode, File installer) {
        this.version = version;
        this.versionCode = versionCode;
        this.installer = installer;
    }

    static OfflineUpdate verify(InputStream input, File directory, PublicKey key, long installed) throws IOException {
        File archive = File.createTempFile("twupdate-", ".zip", directory);
        try {
            try (FileOutputStream output = new FileOutputStream(archive)) { copy(input, output, MAX_PACKAGE, null); }
            try (ZipInputStream zip = new ZipInputStream(new FileInputStream(archive))) {
                requireEntry(zip, "manifest.txt");
                byte[] manifest = readSmall(zip, 2048);
                requireEntry(zip, "manifest.sig");
                byte[] signature = readSmall(zip, 384);
                Signature verifier = Signature.getInstance("SHA256withRSA");
                verifier.initVerify(key);
                verifier.update(manifest);
                if (!(key instanceof RSAPublicKey) || ((RSAPublicKey) key).getModulus().bitLength() != 3072 ||
                        signature.length != 384 || !verifier.verify(signature)) throw new IOException("A assinatura do pacote não é válida.");

                java.util.regex.Matcher fields = MANIFEST.matcher(new String(manifest, StandardCharsets.US_ASCII));
                if (!fields.matches() || !"android".equals(fields.group(1))) throw new IOException("Este pacote não é para Android.");
                long code = Long.parseLong(fields.group(3));
                if (code <= installed) throw new IOException("O pacote precisa ser mais novo que a versão instalada.");
                int size = Integer.parseInt(fields.group(4));
                if (size > MAX_INSTALLER) throw new IOException("O instalador excede o tamanho permitido.");
                requireEntry(zip, "installer.apk");
                File staged = File.createTempFile("verified-", ".apk", directory);
                boolean success = false;
                try {
                    MessageDigest sha = MessageDigest.getInstance("SHA-256");
                    try (FileOutputStream output = new FileOutputStream(staged)) { copy(zip, output, size, sha); }
                    if (staged.length() != size || !hex(sha.digest()).equals(fields.group(5)) || zip.getNextEntry() != null) {
                        throw new IOException("O instalador foi alterado ou está incompleto.");
                    }
                    success = true;
                    return new OfflineUpdate(fields.group(2), code, staged);
                } finally { if (!success) staged.delete(); }
            }
        } catch (GeneralSecurityException error) {
            throw new IOException("Não foi possível verificar a assinatura do pacote.", error);
        } finally { archive.delete(); }
    }

    private static byte[] readSmall(InputStream source, int maximum) throws IOException {
        ByteArrayOutputStream result = new ByteArrayOutputStream();
        copy(source, result, maximum, null);
        return result.toByteArray();
    }

    private static void requireEntry(ZipInputStream zip, String expected) throws IOException {
        ZipEntry entry = zip.getNextEntry();
        if (entry == null || !expected.equals(entry.getName()) || entry.isDirectory()) throw new IOException("Formato de atualização inválido.");
    }

    private static void copy(InputStream input, OutputStream output, int maximum, MessageDigest sha) throws IOException {
        byte[] buffer = new byte[8192];
        int total = 0;
        for (int count; (count = input.read(buffer)) != -1; ) {
            total += count;
            if (total > maximum) throw new IOException("O conteúdo excede o tamanho permitido.");
            output.write(buffer, 0, count);
            if (sha != null) sha.update(buffer, 0, count);
        }
    }

    private static String hex(byte[] bytes) {
        StringBuilder hex = new StringBuilder(bytes.length * 2);
        for (byte value : bytes) {
            hex.append(Character.forDigit((value & 0xff) >>> 4, 16));
            hex.append(Character.forDigit(value & 15, 16));
        }
        return hex.toString();
    }
}
