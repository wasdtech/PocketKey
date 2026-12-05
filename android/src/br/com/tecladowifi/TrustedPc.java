package br.com.tecladowifi;

import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.SecureRandom;
import java.util.Locale;

final class TrustedPc {
    final String address;
    final byte[] fingerprint;
    final byte[] credential;

    TrustedPc(String address, byte[] fingerprint, byte[] credential) {
        this.address = address;
        this.fingerprint = fingerprint;
        this.credential = credential;
    }

    static TrustedPc create(Connection.Invitation invitation) {
        byte[] credential = new byte[32];
        new SecureRandom().nextBytes(credential);
        return new TrustedPc(invitation.address, invitation.fingerprint, credential);
    }

    String confirmationCode() {
        try {
            byte[] digest = MessageDigest.getInstance("SHA-256").digest(credential);
            int code = ((digest[0] & 255) << 8) | (digest[1] & 255);
            return String.format(Locale.ROOT, "%04d", code % 10000);
        } catch (NoSuchAlgorithmException error) {
            throw new IllegalStateException(error);
        }
    }
}
