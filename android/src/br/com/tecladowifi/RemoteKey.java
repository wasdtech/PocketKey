package br.com.tecladowifi;

enum RemoteKey {
    TAB("Tab"), SHIFT_TAB("Shift+Tab"), ESC("Esc"),
    LEFT("Seta para a esquerda"), RIGHT("Seta para a direita"),
    UP("Seta para cima"), DOWN("Seta para baixo"),
    HOME("Home"), END("End"), DELETE("Delete"),
    CTRL_A("Ctrl+A · Selecionar tudo"), CTRL_C("Ctrl+C · Copiar"),
    CTRL_V("Ctrl+V · Colar no PC"), CTRL_Z("Ctrl+Z · Desfazer"),
    CTRL_X("Ctrl+X · Recortar"), CTRL_Y("Ctrl+Y · Refazer");

    final String label;
    RemoteKey(String label) { this.label = label; }
}
