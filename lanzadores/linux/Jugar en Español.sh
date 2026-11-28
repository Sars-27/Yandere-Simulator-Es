#!/bin/bash
# Lanza Yandere Simulator con el traductor al español.
# Usa un escritorio virtual de Wine + ventana sin bordes para que Alt+Tab no cierre el juego.
cd "$(dirname "$0")"

# Resolución del monitor (se detecta sola; si falla usa 2560x1440)
RES=$(xrandr --current 2>/dev/null | awk '/\*/{print $1; exit}')
RES=${RES:-2560x1440}
W=${RES%x*}; H=${RES#*x}

export WINEDLLOVERRIDES="winhttp=n,b"
EXE=$(winepath -w "$PWD/YandereSimulator.exe")
wine explorer /desktop=YandereSimulator,"$RES" "$EXE" \
  -screen-fullscreen 0 -window-mode borderless -popupwindow \
  -screen-width "$W" -screen-height "$H" "$@"
