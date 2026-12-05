package br.com.tecladowifi;

import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.nio.file.Files;
import java.security.cert.CertificateFactory;

public final class UpdatePackageSmoke {
    public static void main(String[] args) throws Exception {
        if (args.length == 6) {
            try (var packageFile = new FileInputStream(args[0]); var cert = new FileInputStream(args[2])) {
                var key = CertificateFactory.getInstance("X.509").generateCertificate(cert).getPublicKey();
                var update = OfflineUpdate.verify(packageFile, new File(args[1]), key, 7);
                try {
                    if (!update.version.equals(args[4]) || update.versionCode != Integer.parseInt(args[5]) ||
                            Files.mismatch(update.installer.toPath(), new File(args[3]).toPath()) != -1)
                        throw new AssertionError("Published APK does not match the release");
                } finally { Files.delete(update.installer.toPath()); }
            }
            System.out.println("Android 0.6.1 to " + args[4] + " package and byte-exact APK verified.");
            return;
        }
        File root = new File(args[0]);
        File work = new File(root, "android");
        if (!work.mkdir()) throw new IOException("Missing test directory");
        var factory = CertificateFactory.getInstance("X.509");
        try (var certStream = new FileInputStream(new File(root, "public.cer"))) {
            var key = factory.generateCertificate(certStream).getPublicKey();
            for (File file : root.listFiles((dir, name) -> name.endsWith(".twupdate"))) {
                boolean valid = file.getName().equals("valid-android.twupdate");
                try (var input = new FileInputStream(file)) {
                    var update = OfflineUpdate.verify(input, work, key, 6);
                    if (!valid || !update.version.equals("0.7.0") || !Files.readString(update.installer.toPath()).equals("test-data"))
                        throw new AssertionError("Unexpected acceptance or payload: " + file);
                    Files.delete(update.installer.toPath());
                } catch (IOException rejected) { if (valid) throw rejected; }
                if (work.list().length != 0) throw new AssertionError("Unverified installer was left in staging");
            }
        }
        System.out.println("Android offline package acceptance and rejection cases OK.");
    }
}
