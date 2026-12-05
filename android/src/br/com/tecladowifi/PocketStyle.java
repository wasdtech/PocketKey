package br.com.tecladowifi;

import android.content.Context;
import android.content.res.ColorStateList;
import android.graphics.Canvas;
import android.graphics.ColorFilter;
import android.graphics.Paint;
import android.graphics.PixelFormat;
import android.graphics.Typeface;
import android.graphics.drawable.Drawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.widget.Button;
import android.widget.TextView;

final class PocketStyle {
    static final String NAME = "PocketKey";
    static final int INK = 0xff0c1820;
    static final int SURFACE = 0xff172a33;
    static final int RAISED = 0xff22343f;
    static final int BORDER = 0xff526976;
    static final int TEXT = 0xffeef6f4;
    static final int MUTED = 0xffb3c7ce;
    static final int MINT = 0xff91f1cd;

    static int dp(Context context, int value) {
        return Math.round(value * context.getResources().getDisplayMetrics().density);
    }

    static GradientDrawable panel(Context context, int color, int border) {
        GradientDrawable shape = new GradientDrawable();
        shape.setColor(color);
        if (color == SURFACE || color == RAISED) {
            shape.setOrientation(GradientDrawable.Orientation.TL_BR);
            shape.setColors(new int[] {color, color == SURFACE ? 0xff11232c : 0xff192d37});
        }
        shape.setCornerRadius(dp(context, 12));
        if (border != 0) shape.setStroke(dp(context, 1), border);
        return shape;
    }

    static Button icon(Button button, String name, boolean above) {
        Context context = button.getContext();
        int id = context.getResources().getIdentifier("key_" + name, "drawable", context.getPackageName());
        Drawable image = context.getDrawable(id).mutate();
        image.setTintList(button.getTextColors());
        int size = dp(context, 22);
        image.setBounds(0, 0, size, size);
        button.setCompoundDrawablesRelative(above ? null : image, above ? image : null, null, null);
        button.setCompoundDrawablePadding(dp(context, above ? 4 : 10));
        return button;
    }

    static void button(Button button, boolean primary) {
        Context context = button.getContext();
        int foreground = primary ? INK : TEXT;
        button.setAllCaps(false);
        button.setTextSize(15);
        button.setTypeface(Typeface.DEFAULT, primary ? Typeface.BOLD : Typeface.NORMAL);
        button.setMinHeight(dp(context, 48));
        button.setPadding(dp(context, 12), dp(context, 8), dp(context, 12), dp(context, 8));
        button.setTextColor(new ColorStateList(new int[][] { {-android.R.attr.state_enabled}, {} },
                new int[] { primary ? 0xff3c5a53 : 0xff8499a1, foreground }));
        button.setBackground(new RippleDrawable(ColorStateList.valueOf(primary ? 0x33111a22 : 0x4491f1cd),
                panel(context, primary ? MINT : RAISED, primary ? 0 : BORDER), null));
        button.setStateListAnimator(null);
    }

    static TextView title(Context context, String label, boolean mark) {
        TextView title = new TextView(context);
        title.setText(label);
        title.setTextColor(TEXT);
        title.setTextSize(27);
        title.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        if (mark) {
            Drawable icon = new KeyboardMark();
            icon.setBounds(0, 0, dp(context, 34), dp(context, 24));
            title.setCompoundDrawablesRelative(icon, null, null, null);
            title.setCompoundDrawablePadding(dp(context, 10));
        }
        return title;
    }

    static final class Monitor extends Drawable {
        private final Paint pen = new Paint(Paint.ANTI_ALIAS_FLAG);
        @Override public void draw(Canvas canvas) {
            canvas.save();
            canvas.translate(getBounds().left, getBounds().top);
            canvas.scale(getBounds().width() / 38f, getBounds().height() / 32f);
            pen.setColor(TEXT);
            pen.setStyle(Paint.Style.STROKE);
            pen.setStrokeWidth(2.2f);
            canvas.drawRoundRect(2, 2, 36, 24, 2, 2, pen);
            canvas.drawLine(19, 24, 19, 30, pen);
            canvas.drawLine(11, 30, 27, 30, pen);
            canvas.restore();
        }
        @Override public void setAlpha(int alpha) { }
        @Override public void setColorFilter(ColorFilter filter) { }
        @Override public int getOpacity() { return PixelFormat.TRANSLUCENT; }
    }

    private static final class KeyboardMark extends Drawable {
        private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);

        @Override public void draw(Canvas canvas) {
            canvas.save();
            canvas.translate(getBounds().left, getBounds().top);
            canvas.scale(getBounds().width() / 34f, getBounds().height() / 24f);
            paint.setColor(TEXT);
            paint.setStyle(Paint.Style.STROKE);
            paint.setStrokeWidth(2f);
            canvas.drawRoundRect(2, 3, 32, 21, 4, 4, paint);
            paint.setStyle(Paint.Style.FILL);
            for (int x = 8; x <= 26; x += 6) canvas.drawCircle(x, 9, 1.25f, paint);
            canvas.drawRoundRect(9, 14, 25, 17, 1.4f, 1.4f, paint);
            canvas.restore();
        }

        @Override public void setAlpha(int value) { }
        @Override public void setColorFilter(ColorFilter filter) { }
        @Override public int getOpacity() { return PixelFormat.TRANSLUCENT; }
    }
}
