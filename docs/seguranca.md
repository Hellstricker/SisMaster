# Segurança: o que o servidor precisa e o que ficou como decisão

Resultado da revisão de segurança (código e site publicado). O que era do código já foi corrigido (ver `CHANGELOG.md`). Este arquivo
lista o que **depende do servidor** (você faz na VPS) e as **decisões** que ficaram abertas.

## 1. Na VPS (fazer uma vez)

### SSH: só por chave e com bloqueio de tentativas
A porta 22 fica aberta para a internet. Antes de desligar a senha, **confirme que você entra por chave** em outra janela.

```bash
# 1. conferir que a chave funciona (de outro terminal): ssh sismaster@IP
# 2. desligar senha e login de root
sudo sed -i 's/^#\?PasswordAuthentication .*/PasswordAuthentication no/' /etc/ssh/sshd_config
sudo sed -i 's/^#\?PermitRootLogin .*/PermitRootLogin no/' /etc/ssh/sshd_config
sudo sshd -t && sudo systemctl reload ssh
# 3. bloquear quem erra a senha várias vezes
sudo apt-get install -y fail2ban && sudo systemctl enable --now fail2ban
```

### Firewall: só 22, 80 e 443
```bash
sudo ufw allow 22/tcp && sudo ufw allow 80/tcp && sudo ufw allow 443/tcp && sudo ufw --force enable && sudo ufw status
```
O SQL Server (1433) e as APIs **não** devem aparecer: o `docker-compose.prod.yml` já não publica essas portas.

### O `.env`
```bash
chmod 600 /opt/sismaster/.env
```
Mantenha uma cópia fora do servidor. `DOMINIO` com o nome do site e `APP_URL=https://<domínio>` (o `implantar.sh` recusa `:80`).

### Backup criptografado
Os bancos têm CPF e dados pessoais. Crie uma senha longa em arquivo só seu e aponte para ela no `.env`:
```bash
sudo install -m 600 -o sismaster /dev/null /etc/sismaster-backup.key
openssl rand -base64 32 | sudo tee /etc/sismaster-backup.key >/dev/null
# no .env:  BACKUP_SENHA_ARQUIVO=/etc/sismaster-backup.key
```
**Guarde essa senha também fora do servidor** (gerenciador de senhas): sem ela o backup não abre. Teste com
`./scripts/producao/backup.sh` e depois `./scripts/producao/testar-restauracao.sh` (ele sabe abrir o `.bak.enc`).

### As APIs sem o usuário `sa`
Veja o cabeçalho de `scripts/producao/criar-usuarios-sql.sh`: três passos (variáveis no `.env`, rodar o script, recriar as APIs).
Se uma API for invadida, o estrago fica no banco dela, e não no servidor de banco inteiro.

### Atualizações do sistema operacional e da imagem .NET
```bash
sudo apt-get update && sudo apt-get -y upgrade
cd /opt/sismaster && docker compose -f docker-compose.yml -f docker-compose.prod.yml build --pull   # traz o runtime .NET corrigido
```
Ligue as atualizações automáticas de segurança: `sudo apt-get install -y unattended-upgrades`.

## 2. Decisões que ficaram abertas

| Assunto | Situação | O que fazer se quiser fechar |
|---|---|---|
| **Revogar sessão na hora** (conta desativada continua valendo até o token vencer: 30 min no admin, 8 h no árbitro). Trocar senha ou e-mail já impede a renovação (carimbo de segurança, 1.14.0); falta derrubar o token que já está em uso | Aceito: o árbitro precisa de sessão longa na quadra; o teto de 12 h limita o dano | Reduzir `JwtSettings:HorasParaExpirarArbitro`, ou checar a conta a cada requisição (custo de uma chamada à Identidade) |
| **Token do placar na URL do WebSocket** (`access_token` na query, vai para o log do proxy) | Limitação do SignalR no navegador | Token de curta duração só para o hub, ou não registrar a query no log do Caddy |
| **Token no `localStorage`** | A CSP agora limita para onde um script pode enviar dados; o risco cai, não some | Mudar para cookie `HttpOnly` (mudança grande, exige CSRF) |
| **CPF: o cadastro revela que um CPF já existe e dá para "reservar" o CPF de outra pessoa** | Limitado a 8 tentativas por hora por conta | Exigir a data de nascimento batendo com o cadastro existente, ou ligação sempre autorizada pela diretoria |
| **Placar e súmula públicos sem filtro de associação ativa** | O id é um GUID difícil de adivinhar; mostra só nome, camisa e estatística | Aplicar a mesma regra de visibilidade da vitrine |
| **Nome do atleta na vitrine sem checar o aceite de imagem (LGPD)** | Decisão jurídica da associação | Mostrar só a camisa para quem não autorizou |
| **`/api/versao` público** (mostra versão e commit) | Útil para suporte; ajuda quem procura falha de versão específica | Exigir login, ou mostrar só a versão |
| **Política de senha** (8 caracteres, letra e número) | Mantida: subir para 10 muda telas e testes | Subir `RequiredLength` em `IdentityConfiguration.cs` e os textos das telas |
| **CSP com `'unsafe-inline'`** | O Next.js e as telas da mesa usam script e estilo inline | Nonces no Next.js e mover os scripts da mesa para arquivos |
| **Bloqueio de conta revela que o e-mail existe** | Necessário para o usuário saber o que fazer | Mensagem única "tente mais tarde" (piora a experiência) |

## 3. Conferir de tempos em tempos
- `npm audit --omit=dev` em `frontend/admin` e `frontend/site`, e `dotnet list package --vulnerable --include-transitive` nas duas APIs.
- Validade do certificado (o Caddy renova sozinho; `docker compose ... logs proxy`).
- Teste de restauração do backup (uma vez por mês).
