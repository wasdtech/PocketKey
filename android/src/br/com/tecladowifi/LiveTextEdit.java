package br.com.tecladowifi;

final class LiveTextEdit {
    final int backspaces;
    final String insertion;

    private LiveTextEdit(int backspaces, String insertion) {
        this.backspaces = backspaces;
        this.insertion = insertion;
    }

    static LiveTextEdit between(String previous, String current) {
        int shared = 0;
        while (shared < previous.length() && shared < current.length()) {
            int point = previous.codePointAt(shared);
            if (point != current.codePointAt(shared)) break;
            shared += Character.charCount(point);
        }
        return new LiveTextEdit(previous.codePointCount(shared, previous.length()), current.substring(shared));
    }
}
