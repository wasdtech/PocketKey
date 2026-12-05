package br.com.tecladowifi;

import com.google.zxing.BarcodeFormat;
import com.google.zxing.qrcode.QRCodeWriter;
import java.util.Arrays;

public final class QrFrameSmoke {
    public static void main(String[] args) throws Exception {
        String text = "twifi2|192.168.1.20|39483|exemplo-de-qr-de-teste";
        int width = 640;
        int height = 480;
        var qr = new QRCodeWriter().encode(text, BarcodeFormat.QR_CODE, 180, 180);
        byte[] frame = new byte[width * height];
        Arrays.fill(frame, (byte) 94);
        for (int y = 0; y < qr.getHeight(); ++y) {
            for (int x = 0; x < qr.getWidth(); ++x) {
                frame[(y + 4) * width + x + 4] = (byte) (qr.get(x, y) ? 34 : 94);
            }
        }
        if (!text.equals(QrFrameDecoder.decode(frame, width, height))) {
            throw new AssertionError("QR dim and off center could not be decoded across the full frame");
        }
        if (QrFrameDecoder.decode(new byte[4], width, height) != null ||
                QrFrameDecoder.decode(new byte[width * height], width, height) != null) {
            throw new AssertionError("Malformed or empty camera frame was accepted");
        }
        System.out.println("QR off center, lower contrast and invalid camera frames OK.");
    }
}
