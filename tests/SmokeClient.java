package br.com.tecladowifi;

import com.google.zxing.BinaryBitmap;
import com.google.zxing.RGBLuminanceSource;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.File;
import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.Base64;
import java.util.concurrent.Executors;
import javax.imageio.ImageIO;
import javax.net.ssl.SSLHandshakeException;

public final class SmokeClient {
    public static void main(String[] args) throws Exception {
        Path run = Path.of(args[0]);
        rejectPair(invitation(run, "cancelled"));
        var declined = invitation(run, "declined");
        rejectPair(declined);
        rejectPair(declined);
        Files.createFile(run.resolve("new-invite"));

        var invite = invitation(run, "pair");
        var pc = TrustedPc.create(invite);
        byte[] wrongFingerprint = pc.fingerprint.clone();
        wrongFingerprint[0] ^= 1;
        try (var client = new Connection()) {
            try {
                client.reconnect(new TrustedPc(pc.address, wrongFingerprint, pc.credential));
                throw new AssertionError("bad fingerprint accepted");
            } catch (SSLHandshakeException expected) { }
        }
        rejectReconnect(pc);
        Files.writeString(run.resolve("confirm.txt"), pc.confirmationCode());
        var attempts = Executors.newFixedThreadPool(2);
        try {
            var first = attempts.submit(() -> tryPair(invite, pc));
            var second = attempts.submit(() -> tryPair(invite, pc));
            if (first.get() == second.get()) throw new AssertionError("invite must authorize exactly one concurrent attempt");
        } finally { attempts.shutdownNow(); }
        rejectPair(invite);

        try (var client = new Connection()) {
            client.reconnect(pc);
            if (!client.supportsShortcuts()) throw new AssertionError("shortcut capability missing");
            if (!client.supportsEditingShortcuts() || !client.send(Connection.SHORTCUT, "CTRL_X")
                    || !client.send(Connection.SHORTCUT, "CTRL_Y")) throw new AssertionError("cut/redo unavailable");
            if (!client.send(0, "digitação, ç e ação 🙂") || !client.send(1, "") || !client.send(2, "") ||
                    !client.send(3, "") || client.send(0, "RECUSE")) throw new AssertionError("wrong acknowledgment");
            if (client.deliver(0, "ADMIN") != Connection.ELEVATED_WINDOW) throw new AssertionError("elevated window not reported");
            if (client.deliver(0, "BLOQUEADO") != Connection.WINDOWS_LOCKED) throw new AssertionError("locked PC not reported");
            ReviewDraft draft = new ReviewDraft();
            draft.edit("Cafe\u0301 👩🏽‍💻\r\nlinha 2");
            var submission = draft.prepare();
            draft.complete(submission, client.send(0, submission.text));
            if (!draft.text().isEmpty() || !client.send(Connection.SHORTCUT, "TAB") ||
                    !client.send(Connection.SHORTCUT, "CTRL_Z")) throw new AssertionError("new input rejected");
        }
        silentPeerDoesNotBlock(pc);
        newSessionReplacesOld(pc);
        rejectFrame(pc, new byte[]{0, 64, 1});
        rejectFrame(pc, new byte[]{9, 0, 0});
        rejectFrame(pc, new byte[]{0, 0, 1, (byte) 0xff});
        rejectFrame(pc, new byte[]{0, 0, 2, 'x'});
        rejectFrame(pc, new byte[]{4, 0, 3, 'S', 'Y', 'S'});
        oldClientToCurrentReceiver(pc);
        try (var client = new Connection()) {
            client.reconnect(pc);
            Thread.sleep(9000);
            expectClosed(client);
        }

        Files.createFile(run.resolve("restart"));
        await(run.resolve("legacy"));
        try (var client = new Connection()) {
            client.reconnect(pc);
            if (client.supportsShortcuts() || !client.send(3, "")) throw new AssertionError("legacy capability fallback failed");
        }
        rejectPair(invitation(run, "expired"));
        try (var client = new Connection()) {
            client.reconnect(pc);
            if (!client.send(0, "reconectou")) throw new AssertionError("restart reconnection failed");
            Files.createFile(run.resolve("revoke"));
            await(run.resolve("revoked"));
            expectClosed(client);
        }
        rejectReconnect(pc);
        System.out.println("QR, approval, invite expiry and reuse, TLS pin, restart, revocation and input checks OK");
    }

    /** Sockets que conectam e não falam nada não podem atrasar o celular legítimo. */
    private static void silentPeerDoesNotBlock(TrustedPc pc) throws Exception {
        var silent = new java.util.ArrayList<java.net.Socket>();
        try {
            for (int i = 0; i < 3; i++) silent.add(new java.net.Socket(pc.address, 39483));
            long start = System.nanoTime();
            try (var client = new Connection()) {
                client.reconnect(pc);
                if (!client.send(3, "")) throw new AssertionError("session behind silent peers rejected");
            }
            if (System.nanoTime() - start > 1_500_000_000L) throw new AssertionError("silent peers delayed the phone");
        } finally {
            for (var socket : silent) socket.close();
        }
    }

    /** O mesmo celular reconectando (outra rede, app reaberto) assume a sessão; a antiga é encerrada. */
    private static void newSessionReplacesOld(TrustedPc pc) throws Exception {
        try (var old = new Connection(); var fresh = new Connection()) {
            old.reconnect(pc);
            if (!old.send(3, "")) throw new AssertionError("first session rejected");
            fresh.reconnect(pc);
            if (!fresh.send(3, "")) throw new AssertionError("replacement session rejected");
            expectClosed(old);
        }
    }

    private static void oldClientToCurrentReceiver(TrustedPc pc) throws Exception {
        try (var client = new Connection()) {
            var dial = Connection.class.getDeclaredMethod("open", String.class, byte[].class);
            dial.setAccessible(true);
            dial.invoke(client, pc.address, pc.fingerprint);
            var input = Connection.class.getDeclaredField("input");
            var output = Connection.class.getDeclaredField("output");
            input.setAccessible(true);
            output.setAccessible(true);
            var fromServer = (DataInputStream) input.get(client);
            var toServer = (DataOutputStream) output.get(client);
            toServer.writeByte(2);
            toServer.write(pc.credential);
            toServer.flush();
            if (fromServer.readUnsignedByte() != 1 || !client.send(3, "")) throw new AssertionError("old client rejected");
            toServer.write(new byte[]{4, 0, 3, 'T', 'A', 'B'});
            toServer.flush();
            if (fromServer.read() >= 0) throw new AssertionError("unnegotiated shortcut accepted");
        }
    }

    private static Connection.Invitation invitation(Path run, String name) throws Exception {
        Path qr = run.resolve(name + ".png");
        await(qr);
        var image = ImageIO.read(qr.toFile());
        int w = image.getWidth();
        int h = image.getHeight();
        var pixels = image.getRGB(0, 0, w, h, null, 0, w);
        String code = new QRCodeReader().decode(new BinaryBitmap(
                new HybridBinarizer(new RGBLuminanceSource(w, h, pixels)))).getText();
        return new Connection.Invitation(code);
    }

    private static void await(Path signal) throws Exception {
        for (int attempt = 0; attempt < 140; attempt++) {
            if (Files.exists(signal)) return;
            Thread.sleep(50);
        }
        throw new AssertionError("missing test signal: " + signal.getFileName());
    }

    private static boolean tryPair(Connection.Invitation invitation, TrustedPc pc) throws Exception {
        try (var client = new Connection()) {
            client.pair(invitation, pc);
            return true;
        } catch (Connection.PairingRejected expected) { return false; }
    }

    private static void rejectPair(Connection.Invitation invitation) throws Exception {
        if (tryPair(invitation, TrustedPc.create(invitation))) throw new AssertionError("invalid invitation accepted");
    }

    private static void rejectReconnect(TrustedPc pc) throws Exception {
        try (var client = new Connection()) {
            client.reconnect(pc);
            throw new AssertionError("unapproved device accepted");
        } catch (Connection.PairingRejected expected) { }
    }

    private static void expectClosed(Connection client) throws Exception {
        try {
            client.send(0, "SESSAO_ENCERRADA");
            throw new AssertionError("closed session accepted an input frame");
        } catch (IOException expected) { }
    }

    private static void rejectFrame(TrustedPc pc, byte[] frame) throws Exception {
        try (var client = new Connection()) {
            client.reconnect(pc);
            var output = Connection.class.getDeclaredField("output");
            var input = Connection.class.getDeclaredField("input");
            var transport = Connection.class.getDeclaredField("transport");
            output.setAccessible(true);
            input.setAccessible(true);
            transport.setAccessible(true);
            ((java.net.Socket) transport.get(client)).setSoTimeout(11000);
            var bytes = (DataOutputStream) output.get(client);
            bytes.write(frame);
            bytes.flush();
            try {
                if (((DataInputStream) input.get(client)).read() >= 0) {
                    throw new AssertionError("invalid frame received an acknowledgment");
                }
            } catch (java.net.SocketTimeoutException error) {
                throw new AssertionError("server didn't close malformed input", error);
            } catch (java.net.SocketException closed) { }
        }
    }
}
