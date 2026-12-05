#!/usr/bin/env bash
# Installs Unity Hub and Firefox inside the Codespace so a Personal licence (.ulf) can be made without a PC.
set -euo pipefail
sudo apt-get update
sudo apt-get install -y --no-install-recommends wget gpg ca-certificates firefox-esr xdg-utils python3 procps \
  libgbm1 libnss3 libasound2 libgtk-3-0 libxss1 libsecret-1-0 libnotify4
wget -qO - https://hub.unity3d.com/linux/keys/public | gpg --dearmor | sudo tee /usr/share/keyrings/Unity_Technologies_ApS.gpg >/dev/null
echo "deb [signed-by=/usr/share/keyrings/Unity_Technologies_ApS.gpg] https://hub.unity3d.com/linux/repos/deb stable main" | sudo tee /etc/apt/sources.list.d/unityhub.list >/dev/null
sudo apt-get update
sudo apt-get install -y unityhub
xdg-settings set default-web-browser firefox-esr.desktop 2>/dev/null || true
echo "Done. Open the Desktop tab (port 6080, password gape), open a terminal there and run: unityhub --no-sandbox --disable-gpu"
