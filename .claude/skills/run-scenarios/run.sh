#!/bin/bash
# テスト用シーンを再生して ScenarioRunner のシナリオを流し、結果を表示する。
# 使い方: run.sh <シーン> [シナリオ ...|all]
#   シーン: T01〜T06 の頭だけでもよい（例: T06）。シナリオを省くと all（そのシーンの既定のシナリオ）。
#   例: run.sh T06 attach-rules ladder-cable cannon
# 終了コード: 0 = すべて PASS / 1 = FAIL あり / 2 = 実行できなかった
set -u
DIR="$(cd "$(dirname "$0")" && pwd)"
B="$DIR/bridge.sh"
ROOT="$(git -C "$DIR" rev-parse --show-toplevel)"
cd "$ROOT" || exit 2

[ $# -ge 1 ] || { sed -n 3,6p "$0"; exit 2; }
SCENE_ARG="$1"; shift
SCENE=$(ls Assets/Scenes/Tests/"$SCENE_ARG"*.unity 2>/dev/null | head -1)
[ -n "$SCENE" ] || { echo "シーンが見つからない: $SCENE_ARG"; exit 2; }
NAMES=("$@"); [ ${#NAMES[@]} -gt 0 ] || NAMES=(all)

field() { bash "$B" status | grep -o "$1: [A-Za-z]*" | head -1 | cut -d' ' -f2; }
wait_compile() {
  for _ in $(seq 1 120); do [ "$(field compiling)" = "False" ] && return 0; sleep 2; done
  echo "コンパイルが終わらない"; exit 2
}

if bash "$B" ping | grep -q TIMEOUT; then echo "エディターが応答しない（Unity が開いているか確認）"; exit 2; fi

# 再生中なら止めてから、変更を取り込んでコンパイルを待つ
[ "$(field playing)" = "True" ] && bash "$B" stop >/dev/null && sleep 2
bash "$B" refresh >/dev/null
sleep 2
wait_compile
[ "$(field compileFailed)" = "True" ] && { echo "コンパイルエラーがある（bridge.sh logs で確認）"; exit 2; }

bash "$B" clear-logs >/dev/null
bash "$B" play "$SCENE" >/dev/null
for _ in $(seq 1 60); do [ "$(field playing)" = "True" ] && break; sleep 1; done
[ "$(field playing)" = "True" ] || { echo "再生が始まらない"; exit 2; }

# ScenarioRunner が現れるまで再試行して開始
started=""
for _ in $(seq 1 30); do
  out=$(bash "$B" hook Run "${NAMES[@]}" | tail -n +6)
  case "$out" in
    started:*) started="$out"; break ;;
    unknown*|"no scenario"*) echo "$out"; bash "$B" stop >/dev/null; exit 2 ;;
  esac
  sleep 1
done
[ -n "$started" ] || { echo "シナリオを開始できない: $out"; bash "$B" stop >/dev/null; exit 2; }
echo "$SCENE: $started"

result=""
for _ in $(seq 1 240); do
  sleep 5
  result=$(bash "$B" hook Scenario | tail -n +6)
  case "$result" in *DONE*) break ;; esac
done
bash "$B" stop >/dev/null

case "$result" in
  *DONE*fail=0*) echo "$result"; exit 0 ;;
  *DONE*) echo "${result%% failures:*}"; echo "失敗:"; echo "${result#* failures: }" | sed 's/ | /\n/g' | sed 's/^/  - /'; exit 1 ;;
  *) echo "20 分で終わらなかった（最後の状態: $result）"; exit 2 ;;
esac
