#!/usr/bin/env bash
# Atualiza o sistema no servidor: backup, versão nova, subida, conferência e, se algo falhar, instruções para voltar atrás.
# Uso (no servidor, na pasta do projeto):  ./scripts/producao/implantar.sh [tag-ou-commit]     (sem argumento, usa o que está no ramo atual)
# Voltar atrás:                            ./scripts/producao/implantar.sh <tag-ou-commit-anterior>
# As migrations do banco são aplicadas sozinhas quando a API sobe. Por isso o backup vem ANTES de tudo: ele é a volta atrás do banco.
set -euo pipefail
cd "$(dirname "$0")/../.."
set -a; . "${ENV_FILE:-./.env}"; set +a
COMPOSE=(docker compose -f docker-compose.yml -f docker-compose.prod.yml)
SIGLA="${SITE_ASSOCIACAO_SIGLA:-ABABAS}"
ANTES="$(git rev-parse --short HEAD)"
# Sem domínio (DOMINIO=":80") o sistema trafega senhas, tokens e CPF em HTTP puro, sem criptografia, e muitos navegadores do celular
# nem abrem. Só segue com isso se for escolha consciente (SISMASTER_PERMITIR_HTTP=1 no .env).
case "${DOMINIO}" in :*)
  if [ "${SISMASTER_PERMITIR_HTTP:-0}" != "1" ]; then
    echo "RECUSADO: DOMINIO=\"${DOMINIO}\" serviria o sistema em HTTP puro (sem HTTPS)."
    echo "Defina DOMINIO com o endereço do site (ex.: sismasterababas.com.br) e APP_URL=https://<DOMINIO> no .env."
    echo "Para aceitar HTTP de propósito (só teste interno): SISMASTER_PERMITIR_HTTP=1 no .env."
    exit 1
  fi ;;
esac
# Endereço para conferir: com domínio, o HTTPS público; só por IP (DOMINIO=":80"), o próprio servidor por HTTP.
BASE="https://${DOMINIO}"
case "${DOMINIO}" in :*) BASE="http://localhost${DOMINIO}" ;; esac

VERSAO_ANTES="$(cat VERSION 2>/dev/null || echo '?')"
echo "Versão atual: $VERSAO_ANTES ($ANTES)"
echo "1/4 backup antes de atualizar"
./scripts/producao/backup.sh

echo "2/4 buscando a versão nova"
if [ -n "${1:-}" ]; then git fetch --tags --quiet; git checkout --quiet "$1"; else git pull --ff-only; fi
# A API mostra estes dois valores em /api/versao e no menu do admin.
export SISMASTER_VERSAO="$(cat VERSION 2>/dev/null || echo desconhecida)" SISMASTER_COMMIT="$(git rev-parse --short HEAD)"
echo "Versão nova: $SISMASTER_VERSAO ($SISMASTER_COMMIT)"
# Grava no .env para que um "docker compose up" manual (reinício, correção) não volte a mostrar "desenvolvimento (local)".
ARQ_ENV="${ENV_FILE:-./.env}"
for chave in SISMASTER_VERSAO SISMASTER_COMMIT; do
  valor="${!chave}"
  if grep -q "^${chave}=" "$ARQ_ENV"; then sed -i "s|^${chave}=.*|${chave}=${valor}|" "$ARQ_ENV"; else printf '%s=%s\n' "$chave" "$valor" >> "$ARQ_ENV"; fi
done

echo "3/4 construindo e subindo"
"${COMPOSE[@]}" up -d --build

echo "4/4 conferindo (até 2 minutos)"
for _ in $(seq 1 24); do
  # 200 = associação existe; 404 = a API respondeu, só não há associação com essa sigla ainda (servidor novo): ambos provam que subiu.
  codigo=$(curl -s --max-time 10 -o /dev/null -w '%{http_code}' "${BASE}/api/publico/associacoes/${SIGLA}" || true)
  if [ "$codigo" = "200" ] || [ "$codigo" = "404" ]; then
    echo "OK: o site respondeu em ${BASE} (HTTP $codigo)"
    exit 0
  fi
  sleep 5
done

echo "FALHOU: o site não respondeu. Para voltar à versão anterior:"
echo "  ./scripts/producao/implantar.sh $ANTES"
echo "Se a versão nova já aplicou uma migration, restaure também o banco do backup feito no passo 1 (docs/producao.md, seção Restaurar)."
exit 1
