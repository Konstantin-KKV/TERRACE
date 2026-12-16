#!/bin/zsh
set -eu
cd "${0:A:h}"
scenarios=(01-trainee 02-mature 03-creative 04-title 05-away 06-veteran 07-specialist 08-anniversary 09-short 10-meadow 11-archive)
if (( $# == 0 )); then
  cat <<'MENU'
TERRACE  /  7.3
 1  Начало карьеры          7  Урок специалиста
 2  Взрослая группа         8  Годовщина
 3  Мастерская и показ      9  Не хватает людей
 4  Борьба за титул        10  Малый выезд
 5  Гостевой сектор        11  Матч в архиве
 6  Ветеран
Каждый запуск создаёт личную копию. В игре выберите «Продолжить».
MENU
  read -r 'number?Номер сценария  '
else
  number="$1"
  shift
fi
[[ "$number" == <1-11> ]] || exit 2
export TERRACE_PLAYTEST_CASE="${scenarios[$number]}"
exec "$PWD/Play Internal.command" "$@"
