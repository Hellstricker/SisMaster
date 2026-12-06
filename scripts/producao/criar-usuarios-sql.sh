#!/usr/bin/env bash
# Cria um login do SQL Server para cada API, com poder só sobre o banco dela (db_owner no próprio banco), em vez de usar o "sa".
# Se uma API for invadida, o estrago fica limitado ao banco dela (e não ao servidor inteiro, nem ao outro banco).
# O db_owner é necessário porque a API aplica as migrations (cria e altera tabelas) sozinha na subida.
#
# Passo a passo (na VPS, com o sistema já no ar, pois os bancos são criados pela primeira subida):
#   1. No .env, acrescente (senhas fortes, SEM aspas simples e SEM ponto e vírgula):
#        DB_USUARIO=sismaster_app
#        DB_SENHA=<senha longa e aleatória>
#        IDENTIDADE_DB_USUARIO=sismaster_identidade
#        IDENTIDADE_DB_SENHA=<outra senha longa e aleatória>
#   2. Rode este script:   ./scripts/producao/criar-usuarios-sql.sh
#   3. Recrie as APIs para usarem os novos logins:
#        docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d campeonato-api identidade-api
#   O "sa" continua existindo (o backup e o healthcheck usam); só as APIs deixam de usá-lo. O script pode rodar de novo (troca a senha).
set -euo pipefail
cd "$(dirname "$0")/../.."
set -a; . "${ENV_FILE:-./.env}"; set +a

PROJETO="${COMPOSE_PROJECT_NAME:-sismaster}"
CONTAINER="${PROJETO}-sqlserver"
SQLCMD=(docker exec "$CONTAINER" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PASSWORD" -C -b)

criar() {
  local banco="$1" usuario="$2" senha="$3"
  [ -n "$usuario" ] && [ -n "$senha" ] || { echo "Defina o usuário e a senha de $banco no .env (veja o cabeçalho deste script)."; exit 1; }
  case "$usuario$senha" in *\'*|*\;*|*\"*) echo "Usuário e senha não podem ter aspas nem ponto e vírgula."; exit 1 ;; esac
  [ "${#senha}" -ge 16 ] || { echo "Use uma senha de pelo menos 16 caracteres para $usuario."; exit 1; }
  echo "Configurando $usuario no banco $banco"
  "${SQLCMD[@]}" -Q "
IF SUSER_ID(N'$usuario') IS NULL CREATE LOGIN [$usuario] WITH PASSWORD = N'$senha', CHECK_POLICY = OFF;
ELSE ALTER LOGIN [$usuario] WITH PASSWORD = N'$senha';"
  "${SQLCMD[@]}" -d "$banco" -Q "
IF USER_ID(N'$usuario') IS NULL CREATE USER [$usuario] FOR LOGIN [$usuario];
ALTER ROLE db_owner ADD MEMBER [$usuario];"
}

criar "${DB_NAME:-SisMaster}" "${DB_USUARIO:-}" "${DB_SENHA:-}"
criar "${IDENTIDADE_DB_NAME:-SisMasterIdentidade}" "${IDENTIDADE_DB_USUARIO:-}" "${IDENTIDADE_DB_SENHA:-}"
echo "Pronto. Agora recrie as APIs (passo 3 no cabeçalho deste script)."
