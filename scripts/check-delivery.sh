#!/usr/bin/env bash
set -euo pipefail

app_url=$1
container=$2
message=$3
management_url=$4

for attempt in {1..40}; do
    if curl -fsS --max-time 2 "$app_url/health" >/dev/null 2>&1; then
        break
    fi
    sleep 1
done
curl -fsS --max-time 3 "$app_url/health" >/dev/null

empty_status=$(curl -sS --max-time 5 -X POST -o /dev/null -w '%{http_code}' "$app_url/send?text=")
[[ "$empty_status" == 400 ]]
printf 'Пустое сообщение отклонено (HTTP 400).\n'

response=$(curl -fsS --max-time 10 --request POST --get --data-urlencode "text=$message" "$app_url/send")
jq -e --arg text "$message" '.queue == "hello" and .text == $text' <<< "$response" >/dev/null
printf 'Сообщение принято: %s\n' "$message"

for attempt in {1..30}; do
    logs=$(docker logs "$container" 2>&1)
    if entry=$(grep -F "Получено сообщение: $message" <<< "$logs"); then
        printf '%s\n' "$entry"
        break
    fi
    sleep 1
done
test -n "${entry:-}"

for attempt in {1..30}; do
    if queue=$(curl -fsS --max-time 3 -u lab:lab-demo "$management_url/api/queues/%2F/hello" 2>/dev/null) &&
        jq -e '(.consumers > 0) and (.messages_ready == 0) and (.messages_unacknowledged == 0) and (.message_stats.ack > 0)' <<< "$queue" >/dev/null; then
        printf 'Очередь hello: потребитель подключён, брокер зарегистрировал подтверждение, очередь пуста.\n'
        exit 0
    fi
    sleep 1
done

printf 'RabbitMQ не подтвердил обработку через API управления.\n' >&2
exit 1
