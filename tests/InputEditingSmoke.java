package br.com.tecladowifi;

public final class InputEditingSmoke {
    public static void main(String[] args) {
        ReviewDraft draft = new ReviewDraft();
        String original = "ação, Cafe\u0301, 👩🏽‍💻\r\nsegunda linha";
        draft.edit(original);
        ReviewDraft.Submission sent = draft.prepare();
        require(sent.text.equals(original.replace("\r\n", "\n")), "Unicode or line breaks changed");
        require(draft.prepare() == null, "second send while waiting");
        draft.complete(sent, false);
        require(draft.text().equals(original), "failed submission lost the draft");

        ReviewDraft.Submission next = draft.prepare();
        draft.cancelSend();
        draft.complete(next, true);
        require(draft.text().equals(original), "late reply cleared a canceled submission");
        draft.complete(draft.prepare(), true);
        require(draft.text().isEmpty(), "acknowledged draft wasn't cleared");

        draft.edit("é".repeat(2049));
        require(draft.prepare() == null, "limit counted characters instead of UTF-8 bytes");
        draft.edit("\u001b");
        require(draft.prepare() == null, "unsupported control character accepted");
        var edit = LiveTextEdit.between("casa certo", "casa certa");
        require(edit.backspaces == 1 && edit.insertion.equals("a"), "ordinary autocorrection changed");
        edit = LiveTextEdit.between("A🙂", "Aç");
        require(edit.backspaces == 1 && edit.insertion.equals("ç"), "surrogate pair split");
        String thumbs = "👍", medium = "🏽", heart = "❤️";
        String family = "👨‍👩‍👧";
        edit = LiveTextEdit.between("ok " + thumbs + medium, "ok ");
        require(edit.backspaces == 1 && edit.insertion.isEmpty(), "skin tone emoji must be one Backspace");
        edit = LiveTextEdit.between("a" + family, "a");
        require(edit.backspaces == 1, "ZWJ family must be one Backspace");
        edit = LiveTextEdit.between(heart, "");
        require(edit.backspaces == 1, "emoji with variation selector must be one Backspace");
        edit = LiveTextEdit.between("x" + thumbs, "x" + thumbs + medium);
        require(edit.backspaces == 1 && edit.insertion.equals(thumbs + medium), "added skin tone must resend the whole emoji");
        edit = LiveTextEdit.between(thumbs + medium, thumbs);
        require(edit.backspaces == 1 && edit.insertion.equals(thumbs), "removed skin tone must resend the base emoji");
        edit = LiveTextEdit.between("Café", "Cafe");
        require(edit.backspaces == 1 && edit.insertion.equals("e"), "combining accent belongs to its letter");
        require(LiveTextEdit.lastStart("ok " + thumbs + medium) == 3, "Erase must remove the whole emoji");
        require(LiveTextEdit.lastStart("") == 0 && LiveTextEdit.count("a" + family + heart) == 3, "grapheme count");
        require(LiveTextEdit.between("", "ç").backspaces == 0, "empty context modified previous field");
        System.out.println("Review draft, uncertain delivery, UTF-8 limit and live edits OK.");
    }

    private static void require(boolean condition, String message) {
        if (!condition) throw new AssertionError(message);
    }
}
