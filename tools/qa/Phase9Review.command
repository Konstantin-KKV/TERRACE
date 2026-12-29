#!/bin/zsh -f
# Internal review only. Never accept a path, extra engine option, or previous profile.
set -eu
cd "${0:A:h}"
if (( $# == 0 )); then
  print 'TERRACE   /   9   /   Private'
  print 'Каждый запуск создаёт новую копию. Сохраняйтесь и загружайтесь в том же сеансе.'
  print 'Each launch creates a separate copy. Save and reload during the same session.'
  read -r 'lang?Язык / Language (ru, en)  '
  read -r 'number?Код задания / Task code (00–12)  '
elif (( $# == 2 )); then
  lang="$1"
  number="$2"
else
  exit 2
fi
[[ "$lang" == ru || "$lang" == en ]] || exit 2
[[ "$number" == 0[0-9] || "$number" == 1[0-2] ]] || exit 2
binary="$PWD/TERRACE.app/Contents/MacOS/TERRACE"
[[ -x "$binary" && ! -L "$binary" && ! -L TERRACE.app ]] || exit 3
if [[ "$number" == 00 ]]; then
  print 'Начните новую игру. / Begin a new game.'
else
  print 'Выберите «Продолжить». / Choose Continue.'
fi
# Automation is opt-in only for isolated QA reruns. Ignore inherited kit/check settings.
verify="${TERRACE_VERIFY_PLAYTEST:-0}"
for key in ${(k)parameters[(I)TERRACE_*]}; do unset "$key"; done
export TERRACE_PLAYTEST_CASE="p9-$number"
flags=()
if [[ "$verify" == 1 ]]; then
  export TERRACE_QA_WINDOW=1 TERRACE_VERIFY_PLAYTEST=1
  flags=(--windowed --resolution 1280x720 --audio-driver Dummy --max-fps 75 --quit-after 3200)
fi
exec "$binary" "${flags[@]}" --rendering-method gl_compatibility -- --language="$lang" --without-local-kit
