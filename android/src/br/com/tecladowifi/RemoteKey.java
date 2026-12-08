package br.com.tecladowifi;

/** Teclas e atalhos enviados ao PC; o nome falado e exibido vem das tabelas de Strings. */
enum RemoteKey {
    TAB("KeyTab"), SHIFT_TAB("KeyShiftTab"), ESC("KeyEsc"),
    LEFT("KeyLeft"), RIGHT("KeyRight"),
    UP("KeyUp"), DOWN("KeyDown"),
    HOME("KeyHome"), END("KeyEnd"), DELETE("KeyDelete"),
    CTRL_A("KeyCtrlA"), CTRL_C("KeyCtrlC"),
    CTRL_V("KeyCtrlV"), CTRL_Z("KeyCtrlZ"),
    CTRL_X("KeyCtrlX"), CTRL_Y("KeyCtrlY");

    private final String key;
    RemoteKey(String key) { this.key = key; }

    String label() { return Strings.get(key); }
}
