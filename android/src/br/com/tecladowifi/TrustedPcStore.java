package br.com.tecladowifi;

import android.content.Context;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.AtomicFile;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.File;
import java.io.FileNotFoundException;
import java.io.FileOutputStream;
import java.io.IOException;
import java.security.KeyStore;
import java.util.Arrays;

import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

final class TrustedPcStore {
    private static final String ALIAS = "tecladowifi.trusted-pc.v1";
    private static final int IV_BYTES = 12;
    private final AtomicFile file;

    TrustedPcStore(Context context) {
        file = new AtomicFile(new File(context.getNoBackupFilesDir(), "trusted-pc.dat"));
    }

    TrustedPc load() throws Exception {
        try (DataInputStream input = new DataInputStream(file.openRead())) {
            if (input.readByte() != 1) throw new IOException("Dados do pareamento incompatíveis");
            byte[] iv = new byte[IV_BYTES];
            input.readFully(iv);
            int size = input.readUnsignedShort();
            if (size < 16 || size > 128) throw new IOException("Dados do pareamento inválidos");
            byte[] ciphertext = new byte[size];
            input.readFully(ciphertext);
            if (input.read() != -1) throw new IOException("Dados do pareamento inválidos");
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.DECRYPT_MODE, key(false), new GCMParameterSpec(128, iv));
            byte[] plaintext = cipher.doFinal(ciphertext);
            try (DataInputStream saved = new DataInputStream(new ByteArrayInputStream(plaintext))) {
                String address = saved.readUTF();
                if (!Connection.isAddress(address)) throw new IOException("Endereço do PC inválido");
                byte[] fingerprint = new byte[32];
                byte[] credential = new byte[32];
                saved.readFully(fingerprint);
                saved.readFully(credential);
                if (saved.read() != -1) throw new IOException("Dados do pareamento inválidos");
                return new TrustedPc(address, fingerprint, credential);
            } finally { Arrays.fill(plaintext, (byte) 0); }
        } catch (FileNotFoundException absent) { return null; }
    }

    void save(TrustedPc pc) throws Exception {
        byte[] plaintext;
        try (ByteArrayOutputStream bytes = new ByteArrayOutputStream(); DataOutputStream data = new DataOutputStream(bytes)) {
            data.writeUTF(pc.address);
            data.write(pc.fingerprint);
            data.write(pc.credential);
            data.flush();
            plaintext = bytes.toByteArray();
        }
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        byte[] ciphertext;
        try {
            cipher.init(Cipher.ENCRYPT_MODE, key(true));
            ciphertext = cipher.doFinal(plaintext);
        } finally { Arrays.fill(plaintext, (byte) 0); }
        byte[] iv = cipher.getIV();
        if (iv.length != IV_BYTES) throw new IOException("Formato de proteção indisponível");
        FileOutputStream output = file.startWrite();
        try {
            DataOutputStream data = new DataOutputStream(output);
            data.writeByte(1);
            data.write(iv);
            data.writeShort(ciphertext.length);
            data.write(ciphertext);
            data.flush();
            file.finishWrite(output);
        } catch (IOException error) {
            file.failWrite(output);
            throw error;
        }
    }

    void forget() throws Exception {
        KeyStore store = KeyStore.getInstance("AndroidKeyStore");
        store.load(null);
        store.deleteEntry(ALIAS);
        file.delete();
    }

    private SecretKey key(boolean create) throws Exception {
        KeyStore store = KeyStore.getInstance("AndroidKeyStore");
        store.load(null);
        SecretKey existing = (SecretKey) store.getKey(ALIAS, null);
        if (existing != null) return existing;
        if (!create) throw new IOException("Chave do pareamento indisponível");
        KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore");
        generator.init(new KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build());
        return generator.generateKey();
    }
}
