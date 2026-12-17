# Manuais do SisMaster

Índice único dos três manuais do sistema, cada um para um público. Clique na seção para abrir direto naquele ponto do manual.

## [Manual da diretoria](manual-diretoria.md)

Gestão da associação, em `/admin`.

Também existe em **PDF com telas** ([manual-diretoria.pdf](manual-diretoria.pdf)), só da Gestão. Para regerar depois de mudar telas ou texto: `scripts/verificar.ps1 -SoManual` (sobe um ambiente descartável com dados fictícios e refaz as capturas em `docs/manual/telas`) e, em seguida, `cd e2e; node manual/gerar-pdf.mjs`.

- [1. Preparar a temporada](manual-diretoria.md#1-preparar-a-temporada) — categorias, locais, página pública, textos legais, campeonato e temporada, abertura das inscrições.
- [Taxa e descontos](manual-diretoria.md#taxa-e-descontos) — tipos de desconto (combinação, indicação, individual), Pix da associação.
- [2. Inscrições](manual-diretoria.md#2-inscrições) — aprovar/recusar, taxa, só associação, apelido, correções, cadastro duplicado, ligação de conta, aviso de pagamento (e-mail/WhatsApp), exportar, gerar cobranças.
- [2B. Torneio aberto e equipes inscritas](manual-diretoria.md#2b-torneio-aberto-e-equipes-inscritas) — campeonato aberto, inscrição de equipe pelo responsável, confirmação dos atletas, aprovação e taxa por atleta.
- [3. Equipes, fases e jogos](manual-diretoria.md#3-equipes-fases-e-jogos) — formar equipes, montar fases, gerar e acompanhar a agenda, W.O.
- [4. Durante e depois do jogo](manual-diretoria.md#4-durante-e-depois-do-jogo) — importação FIBA LiveStats, reabrir súmula, classificação.
- [5. Contas e acessos](manual-diretoria.md#5-contas-e-acessos) — usuários da equipe, contas do público, auditoria.
- [5B. Comunicação, períodos e diretoria](manual-diretoria.md#5b-comunicação-períodos-e-diretoria) — mailing (Mailchimp e limites do plano grátis), períodos e mandatos, painel Hoje.
- [5C. Página pública e textos legais](manual-diretoria.md#5c-página-pública-e-textos-legais)
- [6. Dados pessoais (LGPD)](manual-diretoria.md#6-dados-pessoais-lgpd) — pedidos de titular, textos legais e versionamento.

## [Manual da mesa e da arbitragem](manual-mesa.md)

Súmula e placar pelo celular, em `/arbitros`.

- [1. Achar o jogo](manual-mesa.md#1-achar-o-jogo)
- [2. Preparar a súmula](manual-mesa.md#2-preparar-a-súmula) — relação, rodízio, início.
- [3. Durante o jogo](manual-mesa.md#3-durante-o-jogo) — tempo, estatísticas, placar para TV.
- [4. Se a internet cair](manual-mesa.md#4-se-a-internet-cair)
- [5. Encerrar o jogo](manual-mesa.md#5-encerrar-o-jogo) — encerramento, reabertura com motivo.
- [6. Dicas de quadra](manual-mesa.md#6-dicas-de-quadra)

## [Publicação e operação](producao.md)

Técnico: servidor, segredos e rotina de produção.

- [O que está pronto](producao.md#o-que-está-pronto)
- [O que depende de você](producao.md#o-que-depende-de-você) — hospedagem, domínio/HTTPS, ensaio em produção, go-live, e-mail real, textos legais.
- [Primeira instalação no servidor](producao.md#primeira-instalação-no-servidor)
- [Atualizar e voltar atrás](producao.md#atualizar-e-voltar-atrás)
- [Restaurar o banco de verdade (emergência)](producao.md#restaurar-o-banco-de-verdade-emergência)
- [Banco: SQL Server Express](producao.md#banco-sql-server-express)
- [Segredos](producao.md#segredos)
