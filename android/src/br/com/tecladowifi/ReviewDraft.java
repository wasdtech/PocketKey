package br.com.tecladowifi;

import java.nio.charset.StandardCharsets;

final class ReviewDraft {
    static final int MAX_BYTES = 4096;
    private String text = "";
    private Submission pending;

    static final class Submission {
        final String text;
        private Submission(String text) { this.text = text; }
    }

    String text() { return text; }

    void edit(String edited) {
        if (pending == null) text = edited;
    }

    Submission prepare() {
        if (pending != null || text.isEmpty() || text.length() > MAX_BYTES) return null;
        String normalized = text.replace("\r\n", "\n").replace('\r', '\n');
        for (int i = 0; i < normalized.length(); ) {
            int point = normalized.codePointAt(i);
            if ((Character.isISOControl(point) && point != '\t' && point != '\n') ||
                    (point >= Character.MIN_SURROGATE && point <= Character.MAX_SURROGATE)) return null;
            i += Character.charCount(point);
        }
        if (normalized.getBytes(StandardCharsets.UTF_8).length > MAX_BYTES) return null;
        pending = new Submission(normalized);
        return pending;
    }

    boolean sending() { return pending != null; }

    void complete(Submission submission, boolean accepted) {
        if (submission == null || pending != submission) return;
        pending = null;
        if (accepted) text = "";
    }

    void cancelSend() { pending = null; }
}
