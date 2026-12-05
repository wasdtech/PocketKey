package br.com.tecladowifi;

import android.animation.ValueAnimator;
import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.os.Build;
import android.view.View;
import android.view.animation.LinearInterpolator;

final class PairingPulse extends View {
    private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final ValueAnimator animation = ValueAnimator.ofFloat(0f, 3f);
    private float position;
    private final boolean showDevices;
    private final PocketStyle.Monitor monitor = new PocketStyle.Monitor();

    PairingPulse(Context context) {
        this(context, false);
    }

    PairingPulse(Context context, boolean showDevices) {
        super(context);
        this.showDevices = showDevices;
        setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
        setMinimumHeight(PocketStyle.dp(context, 48));
        paint.setColor(PocketStyle.MINT);
        animation.setDuration(1050);
        animation.setRepeatCount(ValueAnimator.INFINITE);
        animation.setInterpolator(new LinearInterpolator());
        animation.addUpdateListener(frame -> {
            position = (float) frame.getAnimatedValue();
            invalidate();
        });
    }

    @Override protected void onAttachedToWindow() {
        super.onAttachedToWindow();
        if (Build.VERSION.SDK_INT < 26 || ValueAnimator.areAnimatorsEnabled()) animation.start();
    }

    @Override protected void onDetachedFromWindow() {
        animation.cancel();
        super.onDetachedFromWindow();
    }

    @Override protected void onDraw(Canvas canvas) {
        float gap = PocketStyle.dp(getContext(), 19);
        if (showDevices) {
            canvas.save();
            canvas.translate(getWidth() / 2f, getHeight() / 2f);
            float density = getResources().getDisplayMetrics().density;
            canvas.scale(density, density);
            paint.setColor(PocketStyle.TEXT);
            paint.setStyle(Paint.Style.STROKE);
            paint.setStrokeWidth(2);
            canvas.drawRoundRect(-75, -19, -51, 19, 3, 3, paint);
            canvas.drawLine(-66, 14, -60, 14, paint);
            monitor.setBounds(41, -17, 81, 17);
            monitor.draw(canvas);
            canvas.restore();
            paint.setStyle(Paint.Style.FILL);
            paint.setColor(PocketStyle.MINT);
        }
        for (int dot = 0; dot < 3; dot++) {
            double wave = Math.cos((position - dot) * 2 * Math.PI / 3);
            paint.setAlpha(animation.isRunning() ? (int) (171 + 78 * wave) : 235);
            canvas.drawCircle(getWidth() / 2f + (dot - 1) * gap, getHeight() / 2f,
                    PocketStyle.dp(getContext(), 4), paint);
        }
    }
}
