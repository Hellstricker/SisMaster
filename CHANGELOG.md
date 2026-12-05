# Histórico de versões

O número segue `MAIOR.MENOR.CORREÇÃO` (ver `docs/producao.md`, seção "Versões"). Cada versão publicada em produção tem uma tag
`vX.Y.Z` no Git. "Migration" indica mudança no banco, aplicada sozinha quando a API sobe (por isso o backup vem antes).

## 1.0.0 — primeira versão publicada em produção

Migration: sim (só acrescenta colunas, com valor padrão; os dados existentes não mudam).

- **Regras de jogo por temporada** (tela da temporada, card "Regras de jogo"): duração do quarto e da prorrogação (padrão 10 e 5 min;
  o Torneio de Verão usa 7 e 3) e mínimo/máximo de atletas por equipe (padrão 5 a 15; Torneio de Verão, 7 a 10). A súmula e a inscrição de
  equipe guardam os valores com que nasceram: mudar a regra depois não altera jogos nem equipes já criados.
- **Composição de idade por categoria** (opcional), por exemplo 2 atletas com 50+ e 1 com 60+. Na aprovação da equipe, o que faltar exige
  justificativa da diretoria.
- **Jogador coringa**: definido na preparação da súmula e travado ao iniciar o jogo; a cesta de campo dele vale +1 (não vale para lance
  livre), entra no placar e nas estatísticas e sai se a cesta for desfeita. Aviso, sem bloqueio, quando não é o atleta mais velho.
- **Mesa de tempo**: ajuste manual do relógio e do shot clock (só com o relógio parado, nunca com mais tempo do que a última ação do
  período já lançada; registrado só na auditoria); buzina e pausa automática na violação de shot clock; décimos de segundo; tela do shot
  clock separada; trocar a posse não reinicia o shot clock.
- **Correções**: "desfazer último evento" desfazia o evento errado em alguns casos; a etiqueta "Inscrições abertas" aparecia mesmo com as
  inscrições desabilitadas (agora mostra "Inscrições desabilitadas"); o logo e o menu do admin levam ao início.
- **Operação**: `implantar.sh` e `verificar-saude.sh` funcionam só com IP (sem domínio); a versão do sistema aparece no menu do usuário
  do admin e em `/api/versao`.
