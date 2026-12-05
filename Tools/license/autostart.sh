#!/usr/bin/env bash
# Runs every time the Codespace starts: opens Unity Hub on the browser desktop (port 6080) and serves the licence
# file on port 8080 as a page you can copy from. No typing needed.
set -u
LOG=/tmp/gape-autostart.log; exec >>"$LOG" 2>&1
command -v unityhub >/dev/null || bash "$(dirname "$0")/install-hub.sh"
WEB=/tmp/gape-licence; mkdir -p "$WEB"
ULF="$HOME/.local/share/unity3d/Unity/Unity_lic.ulf"
(
  while true; do
    if [ -f "$ULF" ]; then
      { echo '<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width"><title>Unity licence</title>'
        echo '<body style="font:16px sans-serif;margin:16px"><h2>Licence ready</h2>'
        echo '<p>Tap <b>Select all</b>, copy, then paste it as the <code>UNITY_LICENSE</code> secret on GitHub.</p>'
        echo '<button onclick="var t=document.getElementById(&quot;u&quot;);t.focus();t.select()" style="font-size:20px;padding:10px 20px">Select all</button>'
        echo '<textarea id=u readonly style="width:100%;height:60vh;margin-top:12px;font:12px monospace">'
        sed 's/&/\&amp;/g;s/</\&lt;/g;s/>/\&gt;/g' "$ULF"
        echo '</textarea>'; } > "$WEB/index.html.tmp"
    else
      echo '<!doctype html><meta charset=utf-8><meta http-equiv=refresh content=5><body style="font:18px sans-serif;margin:16px"><h2>No licence yet</h2><p>Open the Desktop (port 6080). In Unity Hub: sign in, then gear icon &gt; Licenses &gt; Add &gt; Get a free personal license. This page refreshes by itself.</p>' > "$WEB/index.html.tmp"
    fi
    mv "$WEB/index.html.tmp" "$WEB/index.html"; sleep 5
  done
) &
(cd "$WEB" && python3 -m http.server 8080 --bind 0.0.0.0) &
# wait for the desktop, then keep Unity Hub open on it
for i in $(seq 1 60); do [ -S /tmp/.X11-unix/X1 ] && break; sleep 2; done
while true; do
  pgrep -f "unityhub-bin|/opt/unityhub/unityhub" >/dev/null || DISPLAY=:1 nohup unityhub --no-sandbox >/tmp/unityhub.log 2>&1 &
  sleep 20
done
