package br.com.tecladowifi;

import java.text.BreakIterator;

/**
 * Diferença entre o texto antes e depois de uma edição no modo Ao vivo, em Backspaces e texto novo para o PC.
 * Conta por caractere visível (grafema), não por code point: 👍🏽 tem dois code points e ❤️ também, uma família
 * com ZWJ chega a sete, mas navegadores e controles RichEdit do Windows apagam cada um deles com um só Backspace.
 */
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
        // Um tom de pele acrescentado ou tirado muda o último grafema em comum: ele é apagado e enviado de novo
        // inteiro, em vez de deixar um modificador solto ou apagar o emoji pela metade.
        BreakIterator graphemes = BreakIterator.getCharacterInstance();
        graphemes.setText(previous);
        if (shared < previous.length() && !graphemes.isBoundary(shared)) shared = graphemes.preceding(shared);
        if (shared == previous.length() && shared < current.length()) {
            BreakIterator next = BreakIterator.getCharacterInstance();
            next.setText(current);
            if (!next.isBoundary(shared)) {
                graphemes.setText(previous);
                shared = previous.isEmpty() ? 0 : graphemes.preceding(shared);
            }
        }
        return new LiveTextEdit(count(previous.substring(shared)), current.substring(shared));
    }

    /** Caracteres visíveis no texto. */
    static int count(String text) {
        if (text.isEmpty()) return 0;
        BreakIterator graphemes = BreakIterator.getCharacterInstance();
        graphemes.setText(text);
        int total = 0;
        while (graphemes.next() != BreakIterator.DONE) total++;
        return total;
    }

    /** Início do último caractere visível, para o botão Apagar levar o emoji inteiro. */
    static int lastStart(CharSequence text) {
        if (text.length() == 0) return 0;
        BreakIterator graphemes = BreakIterator.getCharacterInstance();
        graphemes.setText(text.toString());
        return Math.max(0, graphemes.preceding(text.length()));
    }
}
