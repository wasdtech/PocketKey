package br.com.tecladowifi;

import com.google.zxing.BinaryBitmap;
import com.google.zxing.PlanarYUVLuminanceSource;
import com.google.zxing.ReaderException;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;

final class QrFrameDecoder {
    static String decode(byte[] frame, int width, int height) {
        if (frame == null || width < 32 || height < 32 || (long) width * height > frame.length) return null;
        int marginX = width / 8;
        int marginY = height / 8;
        String center = read(frame, width, height, marginX, marginY, width - 2 * marginX, height - 2 * marginY);
        return center != null ? center : read(frame, width, height, 0, 0, width, height);
    }

    /** Só o centro do quadro, onde o QR fica quando a pessoa mira: a leitura mais barata, para a maioria dos quadros. */
    static String decodeCenter(byte[] frame, int width, int height) {
        if (frame == null || width < 32 || height < 32 || (long) width * height > frame.length) return null;
        int marginX = width / 8;
        int marginY = height / 8;
        return read(frame, width, height, marginX, marginY, width - 2 * marginX, height - 2 * marginY);
    }

    private static String read(byte[] frame, int width, int height, int left, int top, int cropWidth, int cropHeight) {
        PlanarYUVLuminanceSource image = new PlanarYUVLuminanceSource(frame, width, height,
                left, top, cropWidth, cropHeight, false);
        try { return new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(image))).getText(); }
        catch (ReaderException ignored) { return null; }
    }
}
