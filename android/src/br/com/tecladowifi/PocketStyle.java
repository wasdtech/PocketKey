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
    /** Problem messages; 9.9:1 on INK, and the text itself always states the problem. */
    static final int ALERT = 0xffffb4a8;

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
        return title(context, label, mark, 24);
    }

    static TextView title(Context context, String label, boolean mark, int size) {
        TextView title = new TextView(context);
        title.setText(label);
        title.setTextColor(TEXT);
        title.setTextSize(size);
        title.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        if (android.os.Build.VERSION.SDK_INT >= 28) title.setAccessibilityHeading(true);
        if (mark) {
            Drawable icon = new KeyboardMark();
            icon.setBounds(0, 0, dp(context, size * 34 / 24), dp(context, size));
            title.setCompoundDrawablesRelative(icon, null, null, null);
            title.setCompoundDrawablePadding(dp(context, size / 2));
        }
        return title;
    }

    /** Icon and label start at the leading edge, as in list-like actions. */
    static Button alignStart(Button button) {
        button.setGravity(android.view.Gravity.START | android.view.Gravity.CENTER_VERTICAL);
        button.setPaddingRelative(dp(button.getContext(), 16), button.getPaddingTop(),
                dp(button.getContext(), 16), button.getPaddingBottom());
        return button;
    }

    /** Keeps a leading icon next to the centered label instead of pinned to the edge. */
    static Button centerIcon(Button button) {
        int minimum = dp(button.getContext(), 12);
        button.addOnLayoutChangeListener((view, left, top, right, bottom, oldLeft, oldTop, oldRight, oldBottom) -> {
            Drawable icon = button.getCompoundDrawablesRelative()[0];
            if (icon == null) return;
            float label = button.getPaint().measureText(button.getText().toString());
            int content = (int) Math.ceil(label) + icon.getBounds().width() + button.getCompoundDrawablePadding();
            int side = Math.max(minimum, (button.getWidth() - content) / 2);
            if (button.getPaddingStart() != side) {
                button.post(() -> button.setPaddingRelative(side, button.getPaddingTop(), side, button.getPaddingBottom()));
            }
        });
        return button;
    }

    /** Borderless control that sits on any surface, used for close and quiet actions. */
    static void plain(Button button) {
        button.setBackground(new RippleDrawable(ColorStateList.valueOf(0x4491f1cd), null,
                panel(button.getContext(), 0xffffffff, 0)));
    }

    /** Viewfinder over the camera: dims the edges and marks the square where the QR should sit. */
    static final class ScanFrame extends android.view.View {
        private final Paint shade = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Paint corner = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final android.graphics.Path hole = new android.graphics.Path();

        ScanFrame(Context context) {
            super(context);
            shade.setColor(0x8c000000);
            corner.setColor(MINT);
            corner.setStyle(Paint.Style.STROKE);
            corner.setStrokeWidth(dp(context, 4));
            corner.setStrokeCap(Paint.Cap.ROUND);
            corner.setStrokeJoin(Paint.Join.ROUND);
            setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
        }

        @Override protected void onDraw(Canvas canvas) {
            float side = Math.min(getWidth(), getHeight()) * 0.7f;
            float left = (getWidth() - side) / 2, top = (getHeight() - side) / 2;
            float radius = dp(getContext(), 18), arm = side * 0.16f;
            hole.reset();
            hole.setFillType(android.graphics.Path.FillType.EVEN_ODD);
            hole.addRect(0, 0, getWidth(), getHeight(), android.graphics.Path.Direction.CW);
            hole.addRoundRect(left, top, left + side, top + side, radius, radius, android.graphics.Path.Direction.CW);
            canvas.drawPath(hole, shade);
            float right = left + side, bottom = top + side;
            android.graphics.Path arms = new android.graphics.Path();
            arms.moveTo(left, top + arm); arms.lineTo(left, top + radius); arms.quadTo(left, top, left + radius, top); arms.lineTo(left + arm, top);
            arms.moveTo(right - arm, top); arms.lineTo(right - radius, top); arms.quadTo(right, top, right, top + radius); arms.lineTo(right, top + arm);
            arms.moveTo(right, bottom - arm); arms.lineTo(right, bottom - radius); arms.quadTo(right, bottom, right - radius, bottom); arms.lineTo(right - arm, bottom);
            arms.moveTo(left + arm, bottom); arms.lineTo(left + radius, bottom); arms.quadTo(left, bottom, left, bottom - radius); arms.lineTo(left, bottom - arm);
            canvas.drawPath(arms, corner);
        }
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
