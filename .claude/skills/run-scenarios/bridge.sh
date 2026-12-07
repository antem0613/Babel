#!/bin/bash
# Unity エディターの EditorBridge にコマンドを送り、返事を表示する。
# 使い方: bridge.sh <コマンド> [引数...]   例: bridge.sh status / bridge.sh hook Scenario
cd "$(git -C "$(dirname "$0")" rev-parse --show-toplevel)"
mkdir -p Temp/EditorBridge
id=$RANDOM$RANDOM
{ echo $id; for a in "$@"; do echo "$a"; done; } > Temp/EditorBridge/request.tmp
mv Temp/EditorBridge/request.tmp Temp/EditorBridge/request.txt
for i in $(seq 1 600); do
  f=Temp/EditorBridge/response-$id.txt
  if [ -f $f ]; then cat $f; rm -f $f; exit 0; fi
  powershell -NoProfile -c "Start-Sleep -Milliseconds 200" >/dev/null
done
echo TIMEOUT
