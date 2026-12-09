package br.com.tecladowifi;

import android.util.Base64;

import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.IOException;
import java.net.InetSocketAddress;
import java.net.InetAddress;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.cert.CertificateException;
import java.security.cert.X509Certificate;
import java.util.concurrent.atomic.AtomicInteger;

import javax.net.ssl.SSLContext;
import javax.net.ssl.SSLSocket;
import javax.net.ssl.TrustManager;
import javax.net.ssl.X509TrustManager;

final class Connection implements AutoCloseable {
    private static final int MAX_PENDING_EDITS = 32;
    private static final int MAX_PAYLOAD_BYTES = 16384;
    static final int SHORTCUT = 4;
    private Socket transport;
    private boolean closed;
    private boolean shortcuts;
    private boolean editingShortcuts;
    private final AtomicInteger pendingEdits = new AtomicInteger();
    private DataInputStream input;
    private DataOutputStream output;

    static final class Invitation {
        final String address;
        final byte[] token;
        final byte[] fingerprint;

        Invitation(String code) {
            if (code.length() > 160) throw new IllegalArgumentException("QR code inválido");
            String[] parts = code.split("\\|", -1);
            // Só twifi2: o twifi1 da 0.2 abria sessão sem credencial nem código de confirmação.
            if (parts.length != 5 || !parts[0].equals("twifi2") ||
                    !parts[2].equals("39483") || !isAddress(parts[1])) {
                throw new IllegalArgumentException("QR code inválido");
            }
            token = Base64.decode(parts[3], Base64.NO_WRAP);
            fingerprint = Base64.decode(parts[4], Base64.NO_WRAP);
            if (token.length != 32 || fingerprint.length != 32) throw new IllegalArgumentException("QR code inválido");
            address = parts[1];
        }
    }

    /**
     * Endereços que um PocketKey na rede local pode ter: faixas privadas, mais 100.64/10 (CGNAT e Tailscale).
     * Um QR ou código colado que aponte para a internet, para o próprio celular ou para link-local é recusado,
     * para que um código plantado não desvie a digitação para um servidor de outra pessoa.
     */
    static boolean isLocalNetwork(String address) {
        if (!isAddress(address)) return false;
        String[] parts = address.split("\\.");
        int a = Integer.parseInt(parts[0]), b = Integer.parseInt(parts[1]);
        int d = Integer.parseInt(parts[3]);
        if (d == 0 || d == 255) return false;
        return a == 10 || (a == 172 && b >= 16 && b <= 31) || (a == 192 && b == 168) || (a == 100 && b >= 64 && b <= 127);
    }

    static boolean isAddress(String address) {
        if (!address.matches("(0|[1-9][0-9]{0,2})(\\.(0|[1-9][0-9]{0,2})){3}")) return false;
        for (String part : address.split("\\.")) {
            if (Integer.parseInt(part) > 255) return false;
        }
        return true;
    }

    void pair(Invitation invitation, TrustedPc pc) throws Exception {
        SSLSocket socket = openModern(invitation.address, invitation.fingerprint);
        // O Windows espera até 25 s pela confirmação local; o celular aguarda um pouco mais.
        socket.setSoTimeout(32000);
        output.writeByte(1);
        output.write(invitation.token);
        output.write(pc.credential);
        finishAuthentication();
        socket.setSoTimeout(5000);
    }

    void reconnect(TrustedPc pc) throws Exception {
        openModern(pc.address, pc.fingerprint);
        output.writeByte(2);
        output.write(pc.credential);
        finishAuthentication();
    }

    boolean supportsShortcuts() { return shortcuts; }
    boolean supportsEditingShortcuts() { return editingShortcuts; }

    private SSLSocket openModern(String address, byte[] fingerprint) throws Exception {
        SSLSocket socket = open(address, fingerprint);
        output.writeByte(0);
        output.flush();
        int capability = input.readUnsignedByte();
        if (capability == 2) {
            shortcuts = true;
            output.writeByte(3);
            output.flush();
            int editing = input.readUnsignedByte();
            if (editing == 0) {
                socket = open(address, fingerprint);
                output.writeByte(0);
                output.flush();
                if (input.readUnsignedByte() != 2) throw new IOException("Capacidade de teclado inválida");
            } else if (editing == 3) editingShortcuts = true;
            else throw new IOException("Capacidade de edição inválida");
            return socket;
        }
        if (capability != 0) throw new IOException("Capacidade de teclado inválida");
        // Windows 0.3 rejects discovery before receiving any device credential.
        return open(address, fingerprint);
    }

    private SSLSocket open(String address, byte[] fingerprint) throws Exception {
        if (!isAddress(address)) throw new IllegalArgumentException("Endereço do PC inválido");
        String[] parts = address.split("\\.");
        byte[] octets = new byte[4];
        for (int i = 0; i < octets.length; i++) octets[i] = (byte) Integer.parseInt(parts[i]);
        X509TrustManager trust = new X509TrustManager() {
            @Override public X509Certificate[] getAcceptedIssuers() { return new X509Certificate[0]; }
            @Override public void checkClientTrusted(X509Certificate[] chain, String type) throws CertificateException {
                throw new CertificateException();
            }
            @Override public void checkServerTrusted(X509Certificate[] chain, String type) throws CertificateException {
                if (chain == null || chain.length == 0) throw new CertificateException();
                chain[0].checkValidity();
                try {
                    byte[] actual = MessageDigest.getInstance("SHA-256").digest(chain[0].getEncoded());
                    if (!MessageDigest.isEqual(actual, fingerprint)) throw new CertificateException();
                } catch (java.security.NoSuchAlgorithmException error) {
                    throw new CertificateException(error);
                }
            }
        };
        SSLContext context = SSLContext.getInstance("TLSv1.2");
        context.init(null, new TrustManager[]{ trust }, null);
        Socket current = replaceTransport();
        current.connect(new InetSocketAddress(InetAddress.getByAddress(octets), 39483), 3500);
        current.setSoTimeout(5000);
        current.setTcpNoDelay(true);
        SSLSocket socket = (SSLSocket) context.getSocketFactory().createSocket(current, address, 39483, true);
        socket.setEnabledProtocols(new String[]{ "TLSv1.2" });
        socket.startHandshake();
        input = new DataInputStream(socket.getInputStream());
        output = new DataOutputStream(socket.getOutputStream());
        return socket;
    }

    private void finishAuthentication() throws IOException {
        output.flush();
        if (input.readUnsignedByte() != 1) throw new PairingRejected();
    }

    /** Resposta do PC: recusado, entregue, ou barrado porque a janela em foco no PC é de administrador (0.9.1+). */
    static final int REFUSED = 0, DELIVERED = 1, ELEVATED_WINDOW = 2, WINDOWS_LOCKED = 3;

    boolean send(int action, String text) throws IOException { return deliver(action, text) == DELIVERED; }

    int deliver(int action, String text) throws IOException {
        byte[] payload = text.getBytes(StandardCharsets.UTF_8);
        if (action == SHORTCUT) {
            if (!shortcuts || payload.length == 0 || payload.length > 16) throw new IllegalArgumentException("Atalho inválido");
        } else if (action < 0 || action > 3 || payload.length > MAX_PAYLOAD_BYTES || (action != 0 && payload.length != 0)) {
            throw new IllegalArgumentException("Mensagem inválida");
        }
        output.writeByte(action);
        output.writeShort(payload.length);
        output.write(payload);
        output.flush();
        return input.readUnsignedByte();
    }

    boolean tryQueueEdit() {
        if (pendingEdits.incrementAndGet() <= MAX_PENDING_EDITS) return true;
        finishEdit();
        return false;
    }

    void finishEdit() { pendingEdits.decrementAndGet(); }

    static final class PairingRejected extends IOException {
        PairingRejected() { super("Sessão inválida"); }
    }

    private synchronized Socket replaceTransport() throws IOException {
        if (closed) throw new IOException("Conexão encerrada");
        if (transport != null) transport.close();
        transport = new Socket();
        return transport;
    }

    @Override public synchronized void close() {
        closed = true;
        if (transport != null) {
            try { transport.close(); } catch (IOException ignored) { }
        }
    }
}
