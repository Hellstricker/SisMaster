# Histórico de versões

O número segue `MAIOR.MENOR.CORREÇÃO` (ver `docs/producao.md`, seção "Versões"). Cada versão publicada em produção tem uma tag
`vX.Y.Z` no Git. "Migration" indica mudança no banco, aplicada sozinha quando a API sobe (por isso o backup vem antes).

## 2.32.0 — Rede de proteção da arquitetura (etapa 0 da modularização)

**Sem migration e sem mudança para quem usa o sistema.** Só testes e organização da solução.

- **Teste de arquitetura:** o controller não pode depender de DbContext, mediator, repositório/entidade, comando nem consulta. As 58 violações de hoje ficam numa lista que só pode diminuir: violação nova falha o teste, e violação corrigida obriga a tirar a linha da lista.
- **Solução (.slnx):** pastas lógicas `WebApps` (as duas APIs) e `Services` (com `Core`, pronta para os módulos). As pastas em disco não mudaram.

## 2.31.0 — Exportar a lista de Associados do período

**Sem migration.**

- **Associados do período:** novo botão "Exportar lista (CSV)" na tela (Associação > Períodos > Associados). O arquivo abre direto no Excel e traz nome, situação (Novo ou Renovou), associado desde, primeiro período, origem e valor pago. CPF e e-mail/telefone só saem se as caixas forem marcadas. A exportação fica registrada na auditoria e o arquivo sai do mesmo quadro que a tela mostra.

## 2.30.3 — Contador de fichas sem ficha vazia e trava de migration

**Sem migration.**

- **Correção:** o contador "Fichas" do resumo da temporada não conta mais ficha sem nenhuma categoria (ficava "1 ficha" com a lista vazia).
- **Teste:** novo teste que falha se o modelo mudar sem migration correspondente (não usa banco).

## 2.30.2 — Correção: inscrição falhava com protocolo repetido

**Sem migration.**

- **Correção:** o site mostrava "Não foi possível concluir o envio agora" para todo mundo que tentava se inscrever. O próximo número de protocolo era calculado pela contagem de fichas da temporada; com uma ficha a menos que o maior número usado, o sistema repetia um protocolo existente (CBM27-0091) e o banco recusava. Agora o número parte do maior já usado. Vale para a inscrição individual, o convite de atleta e a inscrição de equipe.

## 2.30.1 — Ocultar período da página Associe-se, menu e aviso de inscrição

**Migration:** acrescenta a coluna `OcultoNoAssocieSe` em `PeriodosDaAssociacao` (padrão: não oculto; nenhum período atual muda). Faça o backup antes (como sempre que há migration).

- **Período:** nova opção “Ocultar da página Associe-se” em Editar período (Associação > Períodos). O período oculto some da página Associe-se do site e não aceita pedido de associação pelo site; quem já tem pedido nele continua vendo a situação. O quadro e o balanço do admin não mudam, e a lista de períodos marca “oculto na página Associe-se”. Serve para períodos de teste.
- **Site:** o item “Associe-se” entrou no menu principal, visível também para quem não está logado (saiu do menu da conta, para não repetir).
- **Site:** o assistente de inscrição avisa logo no passo 1 quando a pessoa já tem inscrição ativa na temporada, com o protocolo e o link para Minhas inscrições; dá para continuar só para pedir outra categoria.
- **Teste:** o teste de ponta a ponta do assistente de inscrição deixou de depender do ano corrente (tinha o nascimento fixo em 1975 e falhou na virada para 2027).

## 2.30.0 — Fim da ficha “só associação” (etapa 4c)

**Migration:** apaga a tabela `Adesoes`. Tem uma trava: se ainda houver ficha “só associação” sem converter, a migration para com uma mensagem e não apaga nada. **Antes de implantar**, rode “Converter fichas antigas” (versão 2.28.0) em Associados do período de cada período. Faça o backup antes (como sempre que há migration).

- **Removido:** a adesão (`Adesao`), a conversão das fichas antigas, as rotas de aprovar/recusar/reabrir a associação da ficha e “Incluir em categoria”. A API de inscrição não aceita mais `soAssociacao`: quem só quer se associar usa o pedido de associação (Associados do período, ou a página Associe-se do site).
- **Telas:** saíram o filtro “Só associação”, o aviso de conversão e os textos da ficha “só associação” no admin e no site.
- **Manual da diretoria:** texto e PDFs atualizados.

## 2.29.0 — A associação do período substitui o vínculo (etapa 4b)

**Migration:** apaga a tabela `Vinculos` (dado derivado: o que ela guardava já existe nas associações do período). Faça o backup antes (como sempre que há migration).

- **Interno:** quem é associado no período passa a ser lido direto da associação do período (as efetivadas): quadro de associados, "já é associado" na cobrança, mailing e balanço. A tabela e o código do vínculo saem; a conferência da subida da API recria qualquer associação que faltar a partir das fichas.
- **API:** o campo `vinculoOrigem` do quadro de associados saiu (nenhuma tela o usava).
- **Ordem de implantação:** rode a conversão das fichas "só associação" (2.28.0) em todos os períodos antes de implantar a versão que remover a Adesão (2.30.0).

## 2.28.0 — Fim da ficha "só associação" (etapa 4a)

Sem migration.

- **Telas:** a opção "Só associação" saiu do formulário de nova inscrição da diretoria e do assistente de inscrição do site. No lugar, um aviso aponta para Pedidos de associação (gestão) e Associe-se (site).
- **Conversão das fichas antigas:** em Associados do período, o Administrador vê as fichas "só associação" que ainda existem no período e pode convertê-las em pedidos diretos de associação, depois de conferir a lista. A conversão leva a situação, o motivo de recusa e os pagamentos de anuidade, cancela links de pagamento ainda abertos, mantém o aceite de dados da pessoa e apaga a ficha antiga (a auditoria guarda nome, protocolo, situação e valor pago). Não converte quem já tem pedido direto ou inscrição em campeonato no período: essas ficam listadas com o motivo. Faça o backup antes de converter.
- **Interno:** a API ainda aceita criar uma ficha "só associação" (navegador antigo aberto); o código da Adesão e do Vínculo sai nas próximas versões (4b e 4c).

## 2.27.0 — Link de pagamento online e e-mails da associação

**Migration:** adiciona colunas opcionais em `CobrancasOnline` (pedido de associação) e em `PagamentosDaAssociacao` (link de origem). Faça o backup antes (como sempre que há migration).

- **Link online da anuidade:** o pedido de associação sem campeonato, depois de aprovado, tem link de pagamento (cartão) gerado na aprovação. Na gestão: Gerar, Copiar e Cancelar link. No site (Associe-se): "Pagar agora", quando a associação permite que a pessoa gere o próprio link.
- **Baixa automática:** o provedor confirma o pagamento e o sistema lança a anuidade no pedido, uma vez só; a pessoa passa a associada. Estorno no provedor deixa um aviso para a diretoria estornar o pagamento em Associados do período.
- **Sem cobrança dupla:** pagamento registrado à mão, recusa ou desfazer a aprovação cancelam o link aberto.
- **E-mails:** pedido aprovado (com o link, quando existe), recusado (com o motivo) e pagamento confirmado.

## 2.26.0 — Associe-se pelo site e contador de pedidos

Sem migration.

- **Site:** nova página "Associe-se" (e item no menu da conta). A pessoa com cadastro pede a associação de um período sem participar de campeonato, depois de autorizar o tratamento dos dados, e acompanha a situação: em análise, aprovado aguardando pagamento, associado ou recusado (com o motivo). O pagamento da anuidade é combinado com a diretoria, que o registra na tela de gestão (o link de pagamento online vem na próxima versão).
- **Gestão:** o card de cada período mostra quantos pedidos de associação sem campeonato esperam análise.

## 2.25.0 — Pedidos diretos de associação (etapa 2)

**Migration:** adiciona a coluna `Direta` em `AssociacoesDoPeriodo` e cria a tabela `PagamentosDaAssociacao`. Faça o backup antes (como sempre que há migration).

- **Associados do período:** nova seção "Pedidos de associação", para quem pede só a associação, sem campeonato. A diretoria cadastra o pedido (com a autorização LGPD), aprova, recusa com motivo, desfaz a aprovação, registra o pagamento da anuidade, estorna e reabre.
- **Quadro e balanço:** quem se associa direto aparece como "Somente associação" e a anuidade paga entra na receita do período; aprovado e ainda sem pagar, entra no "a receber".
- **Já é associado:** quem pagou a anuidade direto não paga de novo ao se inscrever num campeonato, só a taxa do torneio.
- **União de cadastros:** leva junto o pedido direto de associação; recusa quando os dois cadastros têm associação no mesmo período e a do duplicado já foi paga.

## 2.24.0 — Cadastro central da associação do período (etapa 1)

**Migration:** cria a tabela `AssociacoesDoPeriodo`. Faça o backup antes (como sempre que há migration).

- **Interno:** cada pessoa passa a ter, por período, um registro de associação (pendente, aguardando pagamento, associado ou recusada, com origem e data de início). Ele é mantido em dia junto com as fichas e conferido por inteiro quando a API sobe, então os dados atuais são preenchidos sozinhos. As telas e a cobrança ainda leem o vínculo e a adesão; nas próximas etapas passam a usar este cadastro.
- **Correção interna:** na união de cadastros, o vínculo da pessoa de origem também é refeito.


## 2.23.6 — Mesmas regras de criação de ficha no site e na diretoria

Sem migration.

- **Correção:** o cadastro pela diretoria deixava criar um pedido só de associação para quem já é associado no período; o site já recusava. Agora os dois usam as mesmas regras (torneio aberto, inscrição ativa, já associado, pedido ativo na categoria), só com o texto adequado a cada um.
- **Interno:** as regras ficam num serviço só (`RegrasDeNovaFicha`), primeira etapa da associação do período como cadastro próprio.


## 2.23.5 — Só associação deve apenas a anuidade

Sem migration.

- **Correção:** quem pedia só a associação (sem categoria) devia a anuidade do período mais a taxa de inscrição do torneio da temporada. Agora a taxa do torneio é só de quem participa do campeonato: o pedido só de associação deve apenas a anuidade, no valor, no link de pagamento e no registro manual da taxa.
- **Mensagem:** sem anuidade definida no período, o aviso diz que falta a anuidade (e não a taxa da temporada).


## 2.23.4 — Mailing: funil legível no tema escuro

Sem migration.

- **Tela:** os cartões do funil da campanha (enviados, abriram, clicaram, solicitaram, associados) tinham fundo claro fixo e o texto sumia no tema escuro; agora usam as cores do tema.


## 2.23.3 — Mailing: lista de destinatários mais enxuta

Sem migration.

- **Tela:** a coluna "O que fazer" mostra uma frase curta e o texto completo fica atrás de "Saiba mais"; o aviso sobre o motivo exato da devolução aparece uma vez, acima da tabela. E-mails e links compridos quebram em vez de esticar a linha.


## 2.23.2 — Mailing: devoluções corretas, quem clicou e cruzamento com o período

Sem migration.

- **Correção:** o relatório de envio do Mailchimp usa os status `hard` e `soft`, e o sistema esperava `hardbounce` e `softbounce`; por isso todo e-mail devolvido aparecia como "Recusado pelo Mailchimp". Agora aparecem "Endereço não existe" e "Não entregue (temporário)".
- **Devolvidos:** a lista mostra quantas devoluções, quando foi a última e se o Mailchimp já parou de enviar (endereço limpo) ou o contato saiu da lista, com a orientação de cada caso. O motivo exato (caixa cheia, inativa) não é entregue pela API do Mailchimp e continua só no relatório dele.
- **Quem clicou:** cliques, último clique e links de cada contato, filtro Clicaram, CSV com as colunas novas. Cliques automáticos que o Mailchimp identifica são descartados; os que parecem varredura do provedor vêm marcados.
- **Cruzamento com o período:** seletor de período (o em vigor já marcado) e coluna Depois do clique: Associado, Solicitou (aguardando pagamento, em análise ou recusada), Já era associado antes ou Não solicitou, a partir do primeiro clique e pelo e-mail. Funil no alto da lista.


## 2.23.1 — Manuais da mesa e da diretoria e conferência de layout do mesário

Sem migration.

- **Mesário:** na escolha do jogador para falta técnica ou desqualificante, quem está no banco deixa de aparecer esmaecido (são as faltas que valem para o banco); quem já está fora fica só um pouco mais claro.
- **Layout conferido** em notebook (1366×768), tablet (768×1024) e celular (375×812), sem rolagem lateral nem caixa fora da tela (`e2e/manual/layout-mesario.spec.ts`, via `verificar.ps1 -SoManual -ManualFiltro layout-mesario`).
- **Manuais:** novo `docs/manual-mesa.pdf` (com capturas, para notebook, tablet e celular) e `docs/cola-de-quadra.pdf` (uma página); manual da diretoria regerado para a 2.23 (faltas técnica e desqualificante, assistência, rebote, MIN e +/-).


## 2.23.0 — Técnica do banco vai ao treinador e falta desqualificante

Migration: coluna `ContraTreinador` (padrão falso) em `EventosSumula`; lançamentos antigos continuam contando como antes.

- **Técnica de quem está no banco:** durante o jogo é lançada contra o treinador ("B") e **não conta** como falta do jogador nem da equipe, como na FIBA. O mesário escolhe "Contra o treinador · jogo" (padrão) ou "Contra o jogador · intervalo de jogo" (conta ao jogador e à equipe). Quem está em quadra recebe a técnica direto. A técnica de quem já está fora do jogo vai ao treinador sem perguntar.
- **Falta desqualificante:** botão novo, sempre com confirmação. O jogador fica "FORA · desqualificado", não aceita lançamentos nem entra em quadra. Em quadra conta como falta de equipe; no banco vai ao treinador ("B2").
- **Telas:** tela do mesário com a linha "Banco (treinador)"; página do jogo com **D** no desqualificado e a linha do banco; placar com a lista marca o jogador fora; a importação do FIBA LiveStats avisa quando há falta de tipo desconhecido.
- **Manual da mesa** atualizado. Exclusão por 2 técnicas, 2 antidesportivas ou 1+1 e os tipos da edição FIBA 2026 (flagrante, disruptiva, técnica cat. 1 e 2) ficam para depois da resposta da ABABAS sobre a edição da regra.

## 2.22.0 — Assistência e rebote ligados ao lance, tempo em quadra e +/-

Migration: coluna `EventoRelacionadoId` (opcional) em `EventosSumula`.

- **Mesário:** depois de uma cesta de 2 ou 3 pontos pergunta "Houve assistência?" (companheiros em quadra, ou "Sem assistência"); depois de um erro de 2, 3 ou lance livre pergunta "Quem pegou o rebote?" (ofensivo ou defensivo, ou "Sem rebote"). A assistência fica ligada à cesta e o rebote ao erro; **Desfazer** apaga primeiro a assistência ou o rebote.
- **Servidor:** valida a ligação (assistência de outro jogador do mesmo time; rebote ofensivo do time de quem errou, defensivo do adversário; no máximo uma assistência por cesta e um rebote por erro). Os botões soltos continuam valendo, sem ligação.
- **Site:** o box score do jogo ganha as colunas **MIN** (tempo em quadra) e **+/-** (saldo de pontos), calculadas pelas substituições e pelo relógio.
- **Manual da mesa:** seção sobre assistência e rebote encadeados e sobre MIN e +/-.
- Falta desqualificante e exclusão por técnicas ficaram para depois, até a ABABAS definir a edição da regra.

## 2.21.1 — Jogador do banco não aceita lançamento

Sem migration.

- **Súmula:** quem está no banco não aceita mais pontos, rebotes, assistências, roubadas, tocos, desperdícios nem faltas pessoal e antidesportiva; a mensagem pede para registrar a substituição antes. A **falta técnica** continua valendo para o banco.
- **Rede ruim:** o servidor aceita o lance se o jogador estava em quadra no momento do toque (período e relógio) ou se está em quadra agora, então lance guardado sem rede ou troca registrada com atraso não são recusados à toa.
- **Tela do mesário:** tocar num jogador do banco é recusado na hora, com aviso (exceto na falta técnica).
- **Manual da mesa:** explica a regra.


## 2.21.0 — Placar com a lista de jogadores

Sem migration.

- **Placar com jogadores:** o endereço do placar com `&lista=1` no final mostra, embaixo do placar, todos os relacionados de cada equipe com camisa, nome, pontos e faltas. Pensado para o projetor do ginásio. Faltas em laranja com 4 e vermelho com 5 (linha esmaecida); quem está em quadra aparece com a linha mais clara. Atualiza a cada cesta, falta, substituição, desfazer e encerramento.
- **API pública dos jogadores da partida:** passou a trazer pontos, faltas e se está em quadra; os campos antigos não mudaram.
- **Manual da mesa:** explica o `&lista=1`.


## 2.20.1 — Botão de inscrição para quem já se inscreveu

Sem migration.

- **Campeonatos e página inicial:** quando a conta logada já enviou a inscrição daquela temporada, o botão "Quero me inscrever" vira **Inscrição enviada · acompanhar ›** e leva ao detalhe da ficha. Ficha com todos os pedidos recusados continua permitindo nova inscrição.


## 2.20.0 — Associação por período no site e nos rótulos do admin

Sem migration.

- **Minha conta › Associação:** a aba mostra **Associado em** (por período, com a associação e as datas) e a situação: associado desde…, em andamento ou sem vínculo. Sai a lista de campeonatos.
- **Minhas inscrições:** agrupadas por período, com o selo "Associado desde…" / "Associação em andamento"; torneios abertos em seção própria (participar não associa).
- **Só associação:** quem já é associado no período não vê mais essa opção; o servidor também recusa. O detalhe avisa quando falta só a taxa do campeonato.
- **Admin:** rótulos "Associado em {período}" / "Não associado em …" e textos "no período".
- **API do participante:** `temporadas` virou `periodos` em conta e inscrições (só o site usa).


## 2.19.0 — Etiqueta de estorno, origem da baixa e menu Mais do Financeiro

Com migration (duas colunas em `CobrancasOnline`).

- **Etiqueta de estorno na ficha:** quando a Asaas já devolveu a taxa no cartão e o lançamento continua na ficha, a lista (Financeiro e Inscrições) mostra **Estorno no cartão: acertar a taxa**; some quando o lançamento é estornado.
- **Origem da baixa:** cada baixa e cada estorno de link guardam de onde vieram (aviso da Asaas com o evento, consulta automática ou consulta manual); aparece na janela do link e na auditoria da ficha.
- **Menu "Mais" do Financeiro:** passa a ter posição fixa (não é mais cortado pela tabela) e abre para cima quando falta espaço.
- **Manual da diretoria:** etiqueta e origem da baixa explicadas; PDF regerado.

## 2.18.2 — Nome no estorno e manual da diretoria com a Asaas

Sem migration.

- **Nome de quem pediu:** o aviso do link ("Estorno pedido à Asaas por …") e a auditoria passam a trazer o **nome da conta** (ou o e-mail) no lugar do identificador, no estorno e no cancelamento de link.
- **Tela de Pagamento online:** o texto de quando não há provedor em uso cita a Asaas junto com a Rede e a Stone.
- **Manual da diretoria:** texto, imagens e PDF com a Asaas, os máximos de parcelas por tipo, o estorno no cartão e a ordem certa para devolver uma taxa.

## 2.18.1 — Ajustes da Asaas depois do teste no sandbox

Sem migration.

- **Estorno de cartão parcelado:** a Asaas recusa estornar uma parcela isolada ("Não é possível estornar individualmente esta cobrança"). O botão "Estornar no cartão…" agora estorna o **parcelamento inteiro** de uma vez (1x continua estornando o pagamento).
- **Link automático com parcelas:** o link gerado na aprovação e nos avisos por e-mail e WhatsApp sai com o **máximo de parcelas do tipo** (antes saía sempre à vista), e o e-mail diz "cartão em até Nx".
- **E-mail e tela só com o que a Asaas cobra:** a Asaas só aceita cartão; o e-mail deixou de dizer "cartão ou Pix" e a ficha não oferece Pix para esse provedor.
- **Estorno de taxa:** os textos explicam que a taxa não sai sozinha da ficha (estornar a taxa tira o atleta da efetivação): primeiro "Estornar no cartão…", depois "Ver / estornar pagamentos".
- Webhook da Asaas validado no sandbox (pagamento e estorno): marque também o evento PAYMENT_REFUNDED na lista de eventos.

## 2.18.0 — Parcelas no cartão por tipo e Asaas por link de pagamento

**Com migration** (colunas novas em Associações e Temporadas; os valores atuais são copiados para os três tipos).

- **Parcelas no cartão por tipo de cobrança:** cada associação define o máximo de parcelas de três tipos — **taxa de associação**, **taxa de torneio** e **custos finais** (de 1 a 12). A temporada pode ajustar só a taxa de torneio e os custos finais; vazio usa o padrão da associação. Quando a ficha deve mais de um tipo, vale o menor máximo. O servidor recusa pedido acima do teto.
- **Asaas como terceiro provedor (só cartão):** cada cobrança vira um link de pagamento da Asaas; a pessoa escolhe as parcelas na página da Asaas (que abre com o máximo marcado) e o dinheiro cai mês a mês. A baixa é automática quando as parcelas confirmadas somam o valor. O Pix continua direto com a associação, fora da Asaas.
- **Avisos (webhook) da Asaas:** o endereço e o token ficam no bloco da Asaas em Pagamentos da associação (um por ambiente; cada consulta do token é auditada). O aviso só dispara a consulta.
- **Estorno pelo sistema:** botão "Estornar no cartão…" nos links pagos pela Asaas (ficha e equipe), com motivo obrigatório; estorna todas as parcelas.
- **Ainda não validado com a Asaas de verdade:** o webhook numa URL pública e o fechamento do link depois de pago. Mantenha a Asaas desligada em produção até o teste no sandbox.

## 2.17.0 — Usuários e perfis em tabela

Sem migration.

- **Usuários e perfis (Equipe) em tabela:** nome, e-mail, perfis, associações, último acesso, situação e ação, com ordenação por nome, último acesso e situação. À mostra fica só **Editar** (ou **Reativar**, para quem está desativado); **Redefinir senha**, **Desbloquear** e **Desativar** foram para o menu "⋯". "Aguardando 1º acesso" aparece junto da situação; quem nunca entrou mostra "nunca" no último acesso. No celular a tabela volta a ser cartões. A aba Contas do site não mudou.

## 2.16.0 — Temporada em abas

Sem migration.

- **Detalhe da Temporada em abas:** o cabeçalho com as etapas fica sempre no topo; o resto virou cinco abas — Andamento, Datas e inscrições, Regras de jogo, Financeiro (taxa, plano, aviso de atraso, bonificação, indicação e cobranças) e Categorias e descontos. Cada bloco continua com o seu botão Salvar, e o que cada um salva não mudou.
- **Ponto laranja na aba** quando há edição ainda não salva naquela aba; some ao salvar. As edições não se perdem ao trocar de aba.

## 2.15.0 — Menu lateral e página da associação em blocos

Sem migration.

- **Menu lateral na Gestão** (no celular, botão "☰ Menu"): Início, Usuários e perfis, Acessos ao site e Cobrança do sistema (só Administrador) e Logs. O menu do avatar ficou só com a conta (Minha conta e senha, Trocar perfil, Sair, versão). A área de árbitros não muda.
- **Contadores no menu:** *Início* mostra os pedidos de inscrição esperando análise (temporadas não encerradas, nas associações da pessoa); *Logs* mostra os erros das últimas 24 horas, só para o Administrador (cinza com poucos, laranja a partir de 10). Somem quando zeram. Novo `GET api/gestao/contadores` (duas contagens simples). Fichas com parcela atrasada continuam no painel "Hoje", fora do contador, porque seriam um número que quase nunca zera.
- **Página da associação:** os atalhos viraram quatro blocos — Competição (Períodos, Categorias, Locais), Comunicação (Página pública, Notícias, Mailing), Financeiro e jurídico (Pagamento, Textos legais, Pedidos de correção) e Zona de cuidado (Desativar/Ativar, afastado do Editar dados).

## 2.14.0 — Inscrições e Financeiro mais enxutos

Sem migration.

- **Inscrições:** o cabeçalho encolhe ("Como funciona" e os valores por categoria ficam recolhidos também no computador); as ações da temporada (Financeiro, Taxa e descontos, Valores das categorias, Gerar/Recalcular cobranças, Habilitar/Desabilitar inscrições) vão para o menu **Ações da temporada**; o aviso "Inscrições desabilitadas" fica em tom neutro; os cartões de totais já filtram e a linha repetida de filtros some (sobra "Mostrar todas as fichas" quando há filtro); a barra de aprovação em lote só ganha destaque quando há seleção; cada ficha mostra só os dados que existem (sem "— · — · —") e a data de envio vai para a linha do CPF.
- **Temporada:** com a etapa em "Inscrições abertas" e o interruptor desligado, uma frase explica que as inscrições estão abertas mas novas fichas não estão sendo aceitas.
- **Financeiro:** a ação à mostra por ficha é só **Registrar pagamento** (ou Registrar taxa / Gerar cobrança); Parcelas, Parcelar e Pagamentos foram para o menu **Mais**; "Em aberto" não repete quando já há "Atrasada"; o plano cabe em uma linha.

## 2.13.1 — Ajustes de apresentação na Gestão

Sem migration.

- **Equipes inscritas:** a faixa verde "Fluxo" deixou de quebrar o texto em colunas.
- **Mailing e Pagamento:** o aviso de recurso indisponível fala de forma simples ("fale com o suporte"), sem citar nome de variável do servidor.
- **Temporada:** o botão "Gerar cobranças" vira "Recalcular cobranças" depois que as cobranças já foram geradas.
- **Financeiro:** a "Receita por origem" e os descontos não mostram mais linhas zeradas de "a receber" / "Por ...".

## 2.13.0 — Acessos ao site público

**Migration:** `VisitasAoSite` (tabela nova; aplicada sozinha quando a API sobe).

- **Contagem anônima de visitas ao site público.** Cada página pública aberta (início, campeonatos, campeonato, jogos, notícias, A associação, Contato, Privacidade, Termos, Entrar) vira uma linha com **só o dia, a associação, a página e um código que vale um dia**. Sem cookie, sem guardar IP e sem identificar a pessoa; o código é um HMAC do dia, do endereço e do navegador com a chave do servidor, então ninguém é seguido de um dia para o outro. A área logada (Minha conta, inscrições) não conta.
- **Fica de fora:** robôs e verificadores conhecidos (pelo tipo de navegador), quem ativa o "Não rastrear" (DNT) do navegador e qualquer endereço fora da lista de páginas públicas. O número nunca é exato.
- **Tela "Acessos ao site"** (menu da conta, só o Administrador): visitas, visitantes por dia (média), visitantes no período, inscrições do período, gráfico por dia, páginas mais vistas e quadro por associação; períodos de 7, 30 e 90 dias e filtro por associação.
- Os registros com mais de 24 meses são apagados sozinhos (`Visitas:RetencaoEmMeses`). A gravação é em segundo plano e em lotes: contar visita nunca atrasa nem derruba o site. Limite de 120 chamadas por 10 minutos por endereço.
- **Política de privacidade (texto padrão):** ganhou um parágrafo sobre a contagem anônima. Associações com texto próprio precisam acrescentar o parágrafo e publicar uma versão nova.

## 2.12.1 — Somar perfis de equipe a uma conta que já existe

Sem migration.

- **Quem já tem conta no site não precisa de outro e-mail.** Em Usuários, criar um usuário com o e-mail de uma conta que já existe (em geral a do site, de Jogador) não dá mais erro: a tela pergunta e, confirmado, **soma os perfis de equipe e as associações àquela conta**. Não cria senha nem link novo; a pessoa entra com a senha que já tem e escolhe o perfil ao entrar. Ela recebe um e-mail de aviso do acesso ampliado.
- **Recusas:** e-mail que já é de usuário da equipe (edite na lista), conta desativada e conta com e-mail ainda não confirmado (para ninguém ganhar acesso com o e-mail de outra pessoa). O Administrador de associação continua só podendo dar o perfil de Árbitro, nas associações dele.
- **Quem hoje tem duas contas** (por exemplo `nome@gmail.com` e `nome+admin@gmail.com`): some os perfis à conta principal e use **Desativar** na antiga (nada é apagado, a auditoria continua com o nome).

## 2.12.0 — Vários perfis na mesma conta

Sem migration (os papéis do Identity já aceitavam vários por conta).

- **Uma conta, vários perfis.** Administrador da associação, Árbitro e Jogador podem ser da mesma pessoa, com o mesmo e-mail. Em Usuários e perfis, o perfil virou caixas de marcar. O perfil de Jogador não se marca ali: a própria pessoa o soma no site.
- **A porta de entrada decide o perfil.** Site: sempre Jogador. Gestão: Administrador ou Administrador da associação. Área de árbitros: Administrador da associação, Árbitro ou Transmissão (o Administrador geral entra direto, como Administrador). Se a conta tem mais de um perfil da área, depois da senha aparece "Entrar como…".
- **O token leva um perfil só**, o escolhido, então um perfil nunca amplia o poder do outro. O token também guarda a área em que a sessão começou.
- **Trocar perfil** no menu da conta (só com mais de um perfil na área), sem digitar a senha de novo: o servidor confere se a conta tem o perfil e se ele é da mesma área.
- **Ativar perfil de Jogador:** quem é da equipe e entra pelo site recebe a oferta de somar o perfil de Jogador à própria conta (e-mail já confirmado, mesma senha). A equipe não perde nada.
- **Segurança:** a renovação e a troca de senha mantêm o perfil e a área da sessão; se a conta perder o perfil, a sessão acaba na renovação. Conta da equipe não troca o e-mail pelo site (só o Administrador) e a limpeza de contas não confirmadas nunca apaga conta da equipe. O Administrador da associação só gerencia contas que são só de Árbitro.
- Clientes antigos, que entram sem informar a área, continuam funcionando para contas de um perfil só.

## 2.11.1 — Gerar e recalcular a cobrança também pela tela de Inscrições

Sem migration. No menu "Ações ▾" da ficha (grupo Financeiro) aparecem "Gerar cobrança…" e "Recalcular cobrança…", o mesmo diálogo do Financeiro da temporada, com a mesma trava de inscrições habilitadas.

## 2.11.0 — Gerar e recalcular a cobrança de uma ficha só

Sem migration.

- **Gerar cobrança de uma ficha:** no Financeiro da temporada, fichas sem cobrança final ganham o botão "Gerar cobrança…", que mostra a conta (total das categorias, descontos por combinação, indicação e individuais, valor final e saldo) antes de gravar. Só a ficha escolhida é cobrada.
- **Recalcular a cobrança de uma ficha:** em "Mais ▾ › Recalcular cobrança…", comparando a cobrança atual com a de hoje. Recusa se a conta der o mesmo valor ou se a ficha já pagou mais que o novo valor final (é preciso estornar o excesso antes). Os pagamentos não são alterados.
- **Mesmas travas da temporada:** com as inscrições abertas o botão fica desabilitado, com a explicação; temporada encerrada e categoria sem valor também impedem.
- **Auditoria:** gerar e recalcular ficam registrados, com quem fez e o valor final.
- **API:** GET /api/inscricoes/{id}/cobranca/previa e POST /api/inscricoes/{id}/cobranca.

## 2.10.0 — Plano de parcelas individual e acesso ao Financeiro

Migration: sim (aditiva: colunas `PlanoPrimeiraParcela`, `PlanoNumeroParcelas`, `PlanoDiaVencimento`, `PlanoMotivo`, `PlanoDefinidoPor` e `PlanoDefinidoEm` em `Inscricoes`).

- **Plano de parcelas por ficha:** a diretoria pode dar a uma pessoa outro mês de início, outra quantidade de parcelas ou outro dia de vencimento, no lugar do plano da temporada. O valor continua dividido em parcelas iguais (a última leva a diferença do arredondamento). Quem não tem exceção segue o plano da temporada.
- **Pagamentos intocados:** trocar o plano não altera nenhum pagamento; o que já foi pago continua quitando as parcelas em ordem, a partir da primeira do plano novo.
- **Financeiro da temporada:** nova coluna "Plano" (Da temporada / Individual); na janela de parcelas, "Definir/Alterar plano individual…" (com prévia do cronograma, aviso de parcelas que já nascem vencidas e motivo obrigatório) e "Voltar ao plano da temporada…". Fichas com cobrança gerada em temporada sem plano ganham o botão "Parcelar…".
- **Auditoria:** definir, alterar e remover o plano ficam registrados, com o motivo; a ficha guarda quem definiu e quando.
- **Avisos de atraso e site:** o aviso de atraso nos jogos, a cobrança e a aba Parcelas da conta da pessoa passam a usar o plano efetivo da ficha. O aviso nos jogos deixou de depender de a temporada ter plano.
- **Acesso ao Financeiro:** botão "💰 Financeiro" no topo do detalhe da temporada e, na seção Financeiro, um resumo (previsto e recebido) com "Abrir o Financeiro ›" no lugar da frase com link.

## 2.9.2 — Banco da chave Pix

Migration: sim (aditiva: coluna `BancoPix` em `Associacoes`).

- **Pagamento da associação:** novo campo "Banco" junto da chave Pix (opcional, até 100 caracteres).
- **Mensagens:** quando preenchido, o banco aparece logo depois do favorecido ("Banco: ...") em todo lugar que a chave é exibida: e-mails de aprovação, lembrete e atraso, e texto do WhatsApp (que usam o mesmo bloco "Como pagar").
- Remover a chave Pix limpa também o banco.

## 2.9.1 — Comprovante sempre vai para a diretoria (e-mail e site)

Sem migration.

- **E-mail e WhatsApp de aprovação, lembrete e cobrança:** saíram as frases "(a confirmação é automática)" e "O pagamento online não precisa de comprovante.". O bloco "Como pagar" agora sempre termina com "Depois de pagar, envie o comprovante para a diretoria da associação, que confirma o pagamento.", inclusive quando só existe o link online. Antes o pedido de comprovante só aparecia com Pix ou link manual.
- **Site (Minhas inscrições > Pagar online):** o texto "A confirmação é automática" foi trocado por "Depois de pagar, envie o comprovante para a diretoria da associação.".

## 2.9.0 — Logs: aba "Chamadas de pagamento" (endereço, requisição e resposta da Rede e da Stone)

**Com migration** (tabela `RegistrosDeChamada`; o `implantar.sh` já faz o backup antes).

- **Logs > Chamadas de pagamento:** cada conversa do sistema com a Rede ou a Stone (pedir token, criar link, consultar, cancelar e testar a conexão) fica gravada com o **endereço chamado**, **o que foi enviado** (cabeçalhos e corpo), **o que o provedor respondeu**, o código HTTP e o tempo. Falhas sem resposta (rede, tempo esgotado) também entram, como "Sem resposta". Clicar numa linha abre a requisição e a resposta, para copiar e mandar ao suporte do provedor.
- **Filtros:** período, provedor, resultado (sucesso ou falha), operação, associação e busca no endereço e no texto.
- **Sem segredo nem dado pessoal:** o Client Secret, o token (pedido e resposta), o cabeçalho Authorization (vira "Basic ***" ou "Bearer ***") e CPF, e-mail e telefone são trocados por marcadores antes de gravar. Cada texto é cortado em 4.000 caracteres.
- **Quem vê:** o Administrador vê todas; o Administrador de associação vê só as da sua associação (chamadas sem associação conhecida são só do Administrador). Só leitura.
- **Guarda:** 30 dias para as chamadas com sucesso e 90 dias para as que falharam, apagadas sozinhas uma vez por dia (`Logs__RetencaoDeChamadasEmDias` e `Logs__RetencaoDeChamadasComFalhaEmDias` mudam os prazos; `Logs__ChamadasHabilitado=false` desliga a gravação).
- **Sem risco para o pagamento:** a gravação é em segundo plano, por uma fila; se falhar, a chamada ao provedor segue normalmente.

## 2.8.1 — Link de outro ambiente não vai mais por e-mail; texto do aviso de pagamento melhorado

Sem migration.

- **Corrigido: e-mail com link do simulador depois de ir para produção.** A aprovação, o lembrete e o aviso reaproveitavam o link aberto da ficha sem olhar de qual provedor e ambiente ele era. Quem foi aprovado com a associação no simulador (sandbox) e depois a associação passou para produção continuava recebendo o link antigo do simulador. Agora só se reaproveita link do provedor e do ambiente **em uso**; os de outro ambiente continuam abertos e sendo consultados (se alguém pagar, a baixa acontece), mas não são oferecidos de novo, e um link novo é gerado no ambiente atual. O mesmo vale para o link da anuidade já gerado em outra inscrição da mesma pessoa.
- **Cancelar link que o provedor não conhece mais:** se o provedor responde 404 ao cancelar (o simulador da Rede não guarda os links que cria), o link é cancelado só no sistema, em vez de ficar aberto com "não cancelou". Vale para o cancelamento manual e para o cancelamento na troca de provedor/ambiente.
- **Texto do aviso de pagamento (e-mail e WhatsApp):** abertura "Boa notícia: o seu pedido em ... foi aprovado!", frase própria dizendo o que falta pagar e um bloco "Como pagar" com as formas numeradas (online com cartão ou Pix, Pix direto para a associação, link da associação), cada uma com seus dados e o que fazer depois. O lembrete ("Passando para lembrar...") e a cobrança final usam o mesmo bloco.

## 2.8.0 — Tela de logs: erros do sistema e auditoria

**Com migration** (tabela `RegistrosDeErro`; faça o backup antes, como sempre).

- **Logs > Erros do sistema:** os avisos e erros que antes só apareciam no console do Docker (`docker compose logs ... | grep`) agora são gravados no banco e mostrados numa tela, com filtros por período, gravidade, origem (Rede, Stone, link da taxa, e-mail, Mailchimp...), associação e busca no texto. Erros iguais viram uma linha, com a contagem em "Vezes". Clicar numa linha mostra o detalhe técnico e, para os erros conhecidos (como a negação de permissão da Rede), **o que fazer**. Quando o log cita uma ficha, a associação dela é descoberta sozinha.
- **Quem vê:** o Administrador vê tudo; o Administrador de associação vê só os erros da sua associação (erros gerais do servidor, sem associação, são só do Administrador). Menu da conta > **Logs**.
- **Sem dado pessoal nem segredo:** antes de gravar, o texto passa por uma limpeza que troca e-mail, CPF, telefone, chaves (`sk_...`), tokens, `Bearer` e valores de `senha`/`secret`/`token` por marcadores. Só o motivo da falha fica.
- **Guarda de 90 dias:** o que passou do prazo é apagado sozinho, uma vez por dia (`Logs__RetencaoDeErrosEmDias` muda o prazo; `Logs__ErrosHabilitado=false` desliga a gravação). O console do Docker continua igual.
- **Logs > Auditoria (só o Administrador):** lista, com filtros e páginas, o histórico de "quem fez o quê" nas ações sensíveis (estorno, exportação, importação, desfazer aprovação, troca de provedor...), que já existia no banco e só aparecia dentro de cada ficha. O registro não guarda a associação, por isso esta aba não é aberta ao Administrador de associação.
- **Só leitura:** nada na tela altera ou apaga registros.

## 2.7.3 — Link de pagamento online: falhas visíveis e nada segue sem o link

Sem migration.

- **Aprovação abortada se o link não sai:** com o pagamento online ligado, se o link da taxa não puder ser gerado (credencial recusada, produto sem permissão na Rede, conta sem configuração, provedor fora do ar), a aprovação **não é feita**, nada é gravado e **nenhum e-mail é enviado**. A diretoria vê o motivo na própria janela de aprovação. Antes, a aprovação era gravada e o e-mail saía só com o Pix, sem nenhum aviso. Se a aprovação não manda e-mail (ficha da diretoria sem "avisar por e-mail"), nada depende do link e ela segue.
- **Lembrete, aviso por e-mail e prévia do WhatsApp:** com o link falhando, recusam a operação com o motivo ("O e-mail não foi enviado"), em vez de montar a mensagem sem o link. Taxa já paga, nada a cobrar e data limite vencida continuam sem link, como antes.
- **Aprovar em lote:** as falhas aparecem agrupadas por motivo (uma vez só, com os nomes), em vez de repetir a mesma mensagem por pessoa.
- **Mensagens da Rede mais claras:** "A Rede não aceitou o Client ID e o Client Secret" (token recusado) é diferente de "A Rede negou a permissão para criar links de pagamento com estas credenciais" (a conta entra, mas o produto Link de pagamento não está liberado), e os erros mostram o código de resposta. O motivo também vai para o log do servidor com a ficha.

## 2.7.2 — Aprovar inscrição: sem campo de link quando o pagamento online está ligado

Sem migration.

- **Aprovar inscrição:** com o pagamento online da associação ligado, a janela de aprovação deixa de pedir o link de pagamento (plataforma externa) e avisa que o link online será gerado sozinho na mensagem de pagamento. Antes o campo aparecia mesmo assim, e preenchê-lo impedia o link automático. Com o pagamento online desligado, o campo continua igual; se a ficha já tem um link manual, ele continua aparecendo para poder ser trocado ou apagado.

## 2.7.1 — Mailing: filtro de quem abriu, contadores com a quantidade e limites do plano

Sem migration.

- **Quem abriu:** a lista de destinatários da campanha ganhou o botão "Abriram", ao lado de "Receberam", com a contagem no botão.
- **Quantidade e percentual:** os contadores mostram "120 (45%)" em vez de só o percentual, no resumo da campanha (Abertos e Cliques) e no chip "Abriram" da lista de destinatários. A quantidade vem do relatório do Mailchimp (pessoas únicas que abriram e que clicaram); enquanto o relatório não existe, é calculada pelo percentual.
- **Limites do plano grátis do Mailchimp (250 contatos, 500 e-mails por mês, 250 por dia):** o cartão do Mailchimp mostra os contatos, os e-mails do mês e os de hoje contra o limite, e avisa quando a lista passa de 80% dos contatos. No passo de envio aparece "este envio usa N dos 500 e-mails do mês; restam R", com aviso (sem travar) quando o disparo passaria do limite do mês, do dia ou dos contatos. Se o Mailchimp recusar por limite, a mensagem diz que o limite do plano foi atingido. Quem contratar um plano maior ajusta `Mailing:LimiteDeContatos`, `Mailing:LimiteDeEnviosNoMes` e `Mailing:LimiteDeEnviosNoDia` (0 = sem limite). Os e-mails do mês contam só o que foi disparado pelo SisMaster.

## 2.7.0 — Simulador e produção juntos no pagamento por link

Migration: `SimuladorEProducaoPorProvedor` (a associação guarda o ambiente em uso, cada cobrança guarda o ambiente em que nasceu e cada provedor passa a ter uma conta por ambiente). A conta que já existe vira o conjunto do ambiente em que está; ninguém precisa digitar nada de novo. Faça o backup antes.

- **Dois conjuntos de chaves por provedor:** a tela Pagamento da associação mostra, em cada provedor, o bloco Simulador e o bloco Produção, cada um com as próprias chaves, o próprio "Salvar chaves" e o próprio "Testar conexão". Trocar de ambiente não apaga o outro.
- **Ambiente em uso:** ao lado do provedor em uso há o ambiente em uso. Só dá para usar um conjunto salvo e com a conexão testada. Ligar a produção pede a confirmação "Entendi, quero usar a produção", porque os links passam a cobrar de verdade.
- **Links acompanhados no ambiente de origem:** cada cobrança guarda o ambiente em que nasceu e continua sendo consultada e cancelada com as chaves dele, mesmo depois de a associação mudar de ambiente. Um link criado no simulador não é procurado na produção.
- **Trocar com links abertos:** a pergunta de antes (deixar vencer ou cancelar) agora vale para o provedor e o ambiente que estavam em uso. A tela ganhou a lista "Links abertos" por provedor e ambiente, com "Cancelar estes links" para os que não estão em uso.
- A chave da Stone continua conferida com o ambiente (`sk_test_` só no simulador).

## 2.6.1 — Voltar à página certa depois do login e conexão com os provedores de pagamento

Sem migration.

- **Voltar depois do login:** abrir uma página da gestão sem estar logado levava ao login, mas depois de entrar a pessoa caía no início em vez de voltar à página pedida (o `?voltar=` sem o prefixo `/admin` era descartado). Agora volta para a página certa, também na área dos árbitros.
- **Conexão com a Rede e a Stone:** tenta os endereços IPv4 antes dos IPv6, com prazo por endereço, usa HTTP/1.1, renova as conexões a cada 2 minutos e dá 30 segundos à chamada. O "Testar conexão" do simulador da Rede ficava parado até o tempo acabar, mesmo com a rede boa.
- **Falha de rede explicada:** o teste de conexão diz o motivo (não respondeu a tempo, certificado ou TLS, DNS, conexão bloqueada) em vez de só "tente de novo".
- **Diagnóstico no log:** quando uma chamada ao provedor falha por rede, o servidor grava em que etapa travou (DNS, TCP ou TLS). Não leva credencial nem dado de ninguém.

## 2.6.0 — Pagamento por link com a conta de cada associação

Migration: `ProvedorDePagamentoPorAssociacao` (tabela das contas de pagamento, o provedor em uso na associação e a associação dona de cada cobrança, preenchida nas que já existem). Faça o backup antes.

- **Conta própria:** cada associação guarda a conta dela na Rede ou na Stone e escolhe qual gera os novos links. O dinheiro cai direto na conta da associação. As chaves ficam criptografadas no banco (com `SEGREDOS_CHAVE`) e nunca voltam para a tela.
- **Tela Pagamento da associação:** provedor em uso, chaves de cada provedor, ambiente (simulador ou produção) e "Testar conexão". A Stone confere se a chave combina com o ambiente (`sk_test_` só no simulador).
- **Trocar de provedor sem perder pagamento:** cada cobrança guarda o provedor e a associação de origem e continua sendo acompanhada com as credenciais dela. Ao trocar, se houver links abertos, a diretoria escolhe deixá-los vencer sozinhos (recomendado) ou cancelá-los no provedor antigo. As chaves do provedor anterior não são apagadas.
- **Token da Rede por conta:** antes havia um só para o servidor todo, o que misturaria associações com contas diferentes.
- **Configuração do servidor:** `PAGAMENTOS_PROVEDOR`, `REDE_*` e `STONE_*` saíram do `.env` e do compose, porque a Rede e a Stone agora são configuradas por associação na tela. Fica só `PAGAMENTOS_PROVEDOR=Falso` para dev e testes; em produção, vazio. Quem usava a Rede pelo `.env` precisa informar as chaves na tela.
- **Ainda não validado contra o provedor real:** o "Testar conexão" da Stone (consulta `GET /paymentlinks`).

## 2.5.2 — Prévia fiel e lista de destinatários no mailing

Sem migration. Nada a configurar.

- **Prévia igual ao e-mail enviado:** a prévia da campanha passou a ser o mesmo HTML que vai ao Mailchimp, montado pelo servidor. Só o endereço da associação e o link de cancelar a inscrição, que o Mailchimp preenche, aparecem como texto explicativo.
- **Destinatários da campanha:** em cada campanha enviada, o botão "Ver destinatários" lista todos a quem ela foi enviada, com a situação de cada um (recebeu e abriu, recebeu e não abriu, endereço não existe, não entregue, recusado, cancelou a inscrição). Tem filtros, busca, paginação, "Atualizar lista" e "Baixar CSV" do que está na tela. A lista é lida do Mailchimp na hora.
- **Ainda não validado contra o Mailchimp real:** os relatórios de envio e de cancelamento da campanha.

## 2.5.1 — Convite do mailing no padrão dos e-mails do sistema

Sem migration. Nada a configurar. Quem ainda não publicou a 2.5.0 pode publicar direto esta (`SEGREDOS_CHAVE` continua necessária, ver 2.5.0).

- **Rodapé corrigido:** o convite saía com a marca do endereço aparecendo como texto (`LIST_ADDRESSREQUIRED`). Passou a usar a marca padrão do Mailchimp para o endereço da audiência, que precisa estar cadastrado em Audience, Settings, Audience name and defaults.
- **Visual igual ao dos e-mails transacionais:** faixa azul com o nome da associação, título, botão laranja e fundo creme. O rodapé obrigatório (endereço e "Cancelar inscrição") continua.
- **Campanhas já criadas** com o rodapé antigo: abra a campanha na tela de Mailing, salve de novo e reenvie o teste.

## 2.5.0 — Mailing da associação integrado ao Mailchimp

**Com migration** (`MailingDaAssociacao`: três tabelas novas, sem mexer nas existentes). Faça o backup antes, como de costume.

**Antes de usar:** coloque `SEGREDOS_CHAVE` no `.env` do servidor (32 bytes em Base64, 44 caracteres; guarde uma cópia fora do servidor). Sem ela a tela abre, mas recusa guardar a chave do Mailchimp. Se a chave se perder, as chaves do Mailchimp guardadas deixam de abrir e basta digitá-las de novo; campanhas e histórico não se perdem. `APP_URL` deve ser o endereço público do site, pois os links dos convites partem dele.

- **Tela "Mailing" na associação (administrador e administrador da associação):** cada associação conecta a própria conta do Mailchimp; a chave fica no banco, criptografada (AES-256-GCM).
- **Base externa por CSV:** análise do arquivo (duplicados, inválidos, quem já saiu), declaração da base legal registrada na auditoria e envio ao público do Mailchimp.
- **Campanhas pelo sistema:** cria o convite (botão para campeonatos, entrada ou endereço livre, com marcação de origem), envia e-mail de teste e dispara com confirmação digitada. O disparo só é liberado depois do teste. Totais (enviados, abertura, cliques, descadastros) vêm do Mailchimp.
- **Atualizar situação dos e-mails:** botão que lê do Mailchimp quem se descadastrou ou teve o e-mail barrado e guarda numa lista local; esses endereços ficam fora dos próximos envios. Sem webhook.
- **Ainda não validado contra o Mailchimp real:** a primeira campanha de verdade pode pedir ajustes (mensagens de recusa, rodapé, permissões do plano gratuito).

## 2.4.0 — Adaptador da Stone para o pagamento online (desligado até homologar)

Sem migration. Nada muda em produção enquanto `PAGAMENTOS_PROVEDOR` não for `Stone`.

- **Stone (API Pagar.me v5):** novo provedor de link de pagamento ao lado da Rede: cria, consulta e cancela o link (uso único, cartão parcelado sem juros e Pix, validade até 23h59 do dia pedido). Para ligar: `PAGAMENTOS_PROVEDOR=Stone` e `STONE_CHAVE_SECRETA` no `.env` (`STONE_BASE_URL` e `STONE_DESCRITOR` são opcionais).
- **Ainda a validar no simulador antes de usar de verdade:** se o link aceita Pix na conta, a leitura do status depois do pagamento e a detecção de estorno (hoje um estorno feito no painel da Stone não chega ao sistema). Sem webhook: a baixa segue pelo verificador (a cada 30 segundos).

## 2.3.1 — Troca de e-mail sem o endereço na URL

Sem migration. Nada a configurar depois de publicar.

- **Troca de e-mail da conta:** o link enviado ao e-mail novo leva só a conta e o código; o endereço pedido fica guardado na conta e sai de lá depois da troca. Os links antigos, já enviados, continuam valendo. Publique site e identidade juntos.

## 2.3.0 — Admin mais seguro e rápido, e-mails revisados, acesso por link

Sem migration. Nada a configurar depois de publicar. Publique tudo junto (site, admin e API de identidade): os links novos usam `u=` no lugar do e-mail, e os antigos, já enviados, continuam valendo.

- **Início "Hoje" (admin):** com uma associação só, o início mostra o que precisa de ação: pedidos para analisar, comprovantes a conferir, correções de dados e parcelas atrasadas, cada um com o atalho para a tela certa.
- **Aprovação em lote:** nas inscrições, marque os pedidos sem alerta e aprove de uma vez, com confirmação. Pedidos "fora do esperado" nunca entram: seguem para análise individual.
- **Diálogos próprios no lugar de confirmar/perguntar do navegador:** confirmação ao encerrar inscrições, iniciar ou encerrar temporada e desativar associação; Esc cancela; janelas com foco e leitura por leitor de tela.
- **Navegação:** trilha (Associação › Campeonato › Temporada), título da aba por página, "Pular para o conteúdo", menu da conta por teclado, alvos de toque maiores no celular, campeonatos com situação e "Oculto no site" na associação.
- **E-mails revisados:** links para Minhas inscrições / Minha conta, recusa com caminho de volta, aprovação que informa os outros pedidos da ficha, textos num lugar só, saudação padrão nos e-mails de conta e linguagem sem gênero. "Você já tem uma conta" leva direto à entrada.
- **Acesso da equipe sem senha no e-mail:** usuário criado ou redefinido pela gestão recebe um link de uso único (3 dias) para definir a própria senha. A senha antiga é anulada na hora.
- **Links sem o e-mail na URL:** confirmar e-mail e redefinir senha passam a levar o id da conta.

## 2.2.1 — Correções no menu da conta do site

Sem migration. Nada a configurar depois de publicar.

- **Sair da conta:** numa página da conta (Minha conta, Minhas inscrições, inscrição, convites) a pessoa volta para o início, sem deixar os dados na tela; numa página pública continua onde está. Vale também quando a sessão termina em outra aba.
- **Menu da conta:** estando em Minha conta, "Parcelas e pagamentos" e "Minha conta" passam a trocar a aba, e o menu fecha ao escolher um item.

## 2.2.0 — Site público mais fácil de usar e protocolo com a sigla do campeonato

Sem migration. Nada a configurar depois de publicar.

- **Menu da pessoa no cabeçalho:** "Olá, Fulano ▾" reúne Minhas inscrições, Parcelas e pagamentos, Minha conta e Sair da conta; o ponto laranja avisa quando há taxa a pagar. No celular, um botão "Menu" abre uma lista com a área da pessoa e o site (nada mais fica escondido, como o Contato). Alvos de toque de 44 px ou mais, link "Pular para o conteúdo" e marcação da página atual.
- **Minhas inscrições:** o aviso diz qual inscrição falta pagar e leva até ela; os cartões mostram "Pagar a taxa ›" ou "Ver detalhes ›"; o detalhe ganhou o passo "Pagar a taxa". A mensagem fala só em e-mail.
- **Parcelas:** saldo negativo aparece como "pago a mais R$ X".
- **Campeonatos agrupados:** Inscrições abertas, Em andamento, Próximos e Anteriores (por ano, recolhíveis), com categorias e prazos em cada cartão.
- **Ocultar do site:** botão na tela do campeonato, na gestão, tira o campeonato das páginas públicas (útil para torneios de teste) sem apagar nada; a gestão continua vendo tudo. Usa o campo que já existia.
- **Gestão da diretoria:** o texto "Gestão" da página pública vem do mandato, não mais de um texto digitado à parte.
- **Protocolo com a sigla:** as inscrições novas recebem protocolos como `CBM27-0001` (individual) e `CBM27-E0001` (equipe); os antigos (`2027-0001`) continuam valendo como estão.

## 2.1.0 — Razão da ficha completo e código mais organizado

Migration: `RazaoComPagamentos` (uma coluna e um índice em `LancamentosDaFicha`; preenche o razão com os pagamentos que já existem). Faça o backup antes. Ensaiada em cópia do banco de produção (0,9 s; jogos, súmulas, equipes, atletas, inscrições e pessoas idênticos antes e depois).

- **Razão da ficha com o dinheiro que entra e sai:** cada pagamento recebido vira linhas de crédito (taxa ou saldo, e anuidade quando houver) e cada estorno, linhas de débito que o desfazem, sempre ligadas ao pagamento de origem; os lançamentos originais continuam no histórico. O total pago, a anuidade paga e o saldo agora saem do razão, e dão o mesmo que a conta feita pelos pagamentos (conferido em todos os cenários de teste e, na migração, ficha a ficha). O comprovante, o excedente do provedor e os dados do estorno continuam no pagamento. Na API, o campo `razao` da ficha passa a listar só as linhas do razão, com o estorno como uma linha própria. Valores e telas não mudam.
- **Regras da temporada agrupadas:** a data de referência da idade, as regras de jogo (quarto, prorrogação, elenco, coringa) e a bonificação do rodízio viram um grupo (`RegrasDaTemporada`) dentro da temporada. Mesmas colunas e mesma API; só o código fica mais claro.
- **Estado da mesa separado da súmula:** cronômetro, shot clock e posse de bola viram o `EstadoDaMesa`, separado do registro oficial do jogo (placar, faltas, eventos e trocas). Mesmas colunas e mesmo comportamento da mesa; prepara a mesa offline.

**Depois de publicar:** nada a configurar. Abra uma ficha com pagamento e confira o extrato, o total pago e o saldo, e o balanço do período.

## 2.0.0 — Domínio 2.0: períodos, mandatos, vínculo de associado, razão da ficha e LGPD

**Versão maior: exige ação manual depois de publicar** (ver "Depois de publicar"). Migrations (7, na ordem): `PeriodoObrigatorioEDataDeReferenciaDaIdade`, `MandatoEDiretoriaDoMandato`, `CustoComCompetencia`, `RemoverPerfilDaPessoa`, `AdesaoEVinculoDoPeriodo`, `RazaoDaFicha`, `SegurancaELgpd`. Mudam e movem dados existentes: **faça o backup antes**. Ensaiada em cópia do banco de produção (1,7 s; jogos, súmulas, equipes, atletas, inscrições e pessoas idênticos antes e depois).

- **Período e mandato:** a temporada pertence a um período (obrigatório) e o rótulo "2027" vem dele; `Temporada.Ano` deixa de existir. A diretoria pertence ao **mandato** (gestão eleita, duração livre), que agrupa períodos. Prestação de contas e fechamento de contas continuam no fim do período. A migração cria o mandato **"Gestão provisória"** (01/01 a 31/12/2026) com os cargos atuais.
- **Data de referência da idade:** campo próprio e obrigatório na temporada. Nas temporadas existentes vale 31/12 do ano antigo (o Torneio de Verão fica em 31/12/2027). Aviso, em vez de erro, quando a competição cai fora do período.
- **Vínculo de associado por período:** "já é associado" passa a vir do vínculo da pessoa no período (origem: inscrição, adesão direta ou migração), gravado junto com a ficha, tudo ou nada. A anuidade é cobrada uma vez por período. Nova lista **"A renovar"** no período: quem era associado no anterior e ainda não renovou, com e-mail e telefone.
- **Razão da ficha:** o valor da inscrição, descontos (combinação, indicação, individual), taxa e saldo saem de lançamentos com histórico (geração do cálculo), em vez de colunas soltas. Pagamento parcial, estorno com motivo, pago a mais e excedente do provedor seguem as mesmas regras, agora cobertas por 25 cenários de teste.
- **Custo do sistema com competência:** a despesa tem data de pagamento e competência separadas, então uma despesa paga em dezembro para 2027 cai em 2027.
- **Segurança e LGPD:** ficha de saúde em tabela própria (só a gestão vê); consentimentos (tratamento de dados e uso de imagem) registrados **por período**, com versão e data, e **sem revogação**; filtro global por associação em todas as entidades da associação (a diretoria só enxerga a sua); Pessoa e custo do sistema ficam fora do filtro de propósito.
- **Por baixo:** relógio único no sistema (fuso de Brasília) e enums no lugar de textos (origem da inscrição, origem do vínculo, tipo sanguíneo). `Pessoa.Perfil` global saiu; o que valia ficou no vínculo.

**Depois de publicar:**
1. No admin, em Mandatos, ajustar o mandato provisório e criar o mandato que vale para 2027 (o período 2027 nasce sem mandato). Períodos do mesmo mandato não podem ter lacuna.
2. Conferir o Torneio de Verão: as inscrições estão desligadas (`InscricoesHabilitadas`) e a data final da competição é editável na temporada.
3. O script de zerar o financeiro de temporadas de teste fica só no computador de desenvolvimento (`scripts/manutencao/`, fora do Git).

## 1.16.0 — Transmissão: faixa de placar para o OBS e perfil Transmissão

Sem migration. Só código.

- **Faixa do OBS:** a tela do placar aceita `?transmissao=1`: fundo transparente e uma faixa compacta, centralizada embaixo, com placar, período e tempo, shot clock e total de faltas de cada equipe (vermelho a partir de 5). Sem topo, sem aviso de conexão e sem rodapé de fim de jogo por cima da imagem.
- **Perfil Transmissão:** novo perfil, criado só pelo Administrador, com uma ou mais associações. Entra em `/arbitros` e vê só os jogos em andamento e os agendados para hoje, com **Copiar link da faixa** e **Abrir faixa**. Não acessa mais nada (testado em todas as rotas). Sessão longa, como a do árbitro.

## 1.15.0 — E-mails que não chegam: cadastro mais seguro, Contas do site e último acesso

Sem migration: o último acesso fica na conta da Identidade (claim), sem tabela nova.

- **Cadastro no site:** novo campo **Confirme o e-mail** (os dois precisam ser iguais; colar não é aceito) e a sugestão *Você quis dizer …?* quando o domínio parece erro de digitação de um comum (gmial.com, hotmal.com…), com **Usar este** ou **Está certo, manter**. A tela "Confirme seu e-mail" ganhou **Digitei o e-mail errado**.
- **Falha no envio do e-mail de confirmação:** a pessoa vê "Algo deu errado. Tente novamente ou informe o problema à direção." e a conta recém-criada não fica para trás.
- **Contas do site (Administrador):** nova aba em Usuários com as contas do público, e-mail com o meio escondido, situação, último link, último acesso, ficha ligada, data de exclusão automática, contadores e filtro *Só sem confirmar*. Em contas sem confirmar: **Reenviar link** e **Corrigir e-mail**.
- **Último acesso:** gravado a cada login/renovação (no máximo a cada 5 minutos) e exibido na lista da equipe e em Contas do site.
- **Aviso "Inscrição recebida (protocolo)":** a diretoria pode reenviar à pessoa o e-mail com o protocolo da inscrição, no menu de avisos da inscrição.

## 1.14.0 — A pessoa altera os próprios dados e carimbo de segurança

Migration: `PedidosDeCorrecaoDeDados` (uma tabela nova). Só acrescenta; nada existente muda. Faça o backup antes.

- **Minha conta › Dados pessoais (site):** a pessoa altera na hora telefone (e se é WhatsApp), apelido, RG, Instagram, endereço (com busca por CEP), tipo sanguíneo e contato de emergência. Cada alteração fica na auditoria como feita pela própria pessoa. Tipo sanguíneo e emergência só a gestão vê.
- **Pedido de correção:** nome, data de nascimento e sexo definem a categoria; a pessoa pede (com motivo) e acompanha em "Meus pedidos". Na gestão, a associação tem a tela **Pedidos de correção**: a diretoria aprova ou recusa (a recusa exige motivo). Ao aprovar, o sistema avisa se a pessoa deixaria de caber numa categoria em que está inscrita (e pede confirmação) ou que o nome muda também no histórico. A inscrição não é desfeita sozinha. A pessoa recebe e-mail com a decisão. O CPF continua só com o Administrador. Ainda não há anexo de documento no pedido.
- **Troca de e-mail da conta:** a pessoa informa o novo e-mail e a senha atual; o link de confirmação vai para o e-mail novo (vale 1 hora) e o antigo recebe um aviso. A troca só vale ao abrir o link; o login e o cadastro passam a usar o e-mail novo. Endereço que já tem conta recebe a mesma resposta, sem revelar nada.
- **Carimbo de segurança:** o token de login passa a levar o carimbo da conta. Trocar a senha (pela pessoa, por recuperação ou pelo Administrador) ou o e-mail muda o carimbo, e as sessões abertas antes deixam de renovar (caem em até 30 minutos). O aparelho que trocou a senha continua conectado.

## 1.13.0 — Cobrança do sistema e telefone é WhatsApp

Migrations: `CobrancaDoSistema` (4 tabelas novas) e `TelefoneEWhatsapp` (uma coluna em Pessoas, padrão "não"). Só acrescentam; nada existente muda. Faça o backup antes.

- **Cobrança do sistema (só o Administrador):** menu "Cobrança do sistema" no menu do usuário. Cadastro dos custos do sistema (hospedagem, domínio, e-mail, desenvolvimento, suporte; mensal, anual ou único), valor base por associado no período (custos ÷ associados, mais a margem de lucro do período, com associados previstos opcionais), cobrança gerada com o cálculo guardado e valor cobrado ajustável, cobrança complementar para associados que entram depois, pagamentos (parcial, estorno com motivo) e visão geral por período. Tudo auditado; a associação não vê nada disso.
- **Telefone é WhatsApp:** nova marca na Nova inscrição, em "Corrigir dados da ficha", no assistente de inscrição e em "Minha conta" do site, e a coluna `whatsapp` na importação. Os telefones já cadastrados ficam como "não é WhatsApp" até alguém confirmar; trocar o número remove a marca. O botão "Avisar por WhatsApp" só funciona para telefone marcado (o servidor também recusa o registro). A exportação CSV ganhou a coluna "Telefone é WhatsApp".

## 1.12.3 — "A receber" por campeonato com a anuidade pendente

Sem migrations.

- **Balanço, filtro por campeonato:** o "A receber" passa a incluir a anuidade pendente das fichas daquele campeonato (antes ela só aparecia no período inteiro, e o filtro mostrava zero).
- A anuidade conta uma vez por pessoa no período, mesmo com mais de uma ficha aguardando pagamento (antes, duas fichas da mesma pessoa somavam a anuidade em dobro).

## 1.12.2 — Busca de endereço pelo CEP

Sem migrations.

- **Busca por CEP** na Nova inscrição, em "Corrigir dados da ficha" e no passo "Dados complementares" do site: com os 8 dígitos, o sistema consulta o ViaCEP (gratuito) e preenche logradouro, bairro, cidade e UF só nos campos vazios. Se o CEP não existir ou o serviço estiver fora, o endereço continua podendo ser digitado.
- A consulta sai do servidor (rota `/api/cep/{cep}`, com login e limite de 60 por 10 minutos por conta): só o CEP vai para fora, nunca dado da pessoa. Nova política de acesso `GestaoOuParticipante`.

## 1.12.1 — E-mail de aprovação com o valor, origem dos associados e "A receber" no balanço

Sem migrations.

- **E-mail de aprovação** (inscrição e associação): passa a trazer o valor a pagar (anuidade + taxa do torneio), Pix e links, como o reenvio do aviso. Se a montagem da mensagem falhar, a falha vai para o log e não derruba a aprovação. Sem nada a pagar, diz que já está efetivado.
- **Associados do período:** quem só se associou aparece com origem "Somente associação", e não mais ligado a um campeonato.
- **Balanço:** as receitas passam a incluir pagamentos feitos antes de o período começar (antes eram descartados pela data). "A receber" agora soma também a taxa e a anuidade de quem foi aprovado e ainda não pagou, com o detalhamento na tela.

## 1.12.0 — Dados complementares da inscrição e jogo ao vivo opcional no site

Migrations: sim (2), **só adicionam colunas** (`AoVivoNoSiteDaAssociacao` e `DadosComplementaresDaInscricao`); nada é apagado.

- **Dados complementares** (todos opcionais), vindos da planilha da ABABAS 2026: RG, Instagram, endereço (CEP, logradouro, número, complemento, bairro, cidade, UF), tipo sanguíneo (com a opção "Não sei"), contato e telefone de emergência — na **pessoa**, valendo para todas as temporadas — e o último ano em que jogou basquete, na ficha da temporada.
  - **Nova inscrição (gestão):** bloco "Dados complementares". Em pessoa já cadastrada só entra o que faltava; para corrigir, "Corrigir dados da ficha" (a correção grava na auditoria os campos mudados, sem os valores).
  - **Inscrição pelo site:** passo novo "Dados complementares" (pode ser pulado); os dados voltam preenchidos na próxima inscrição.
  - **Importação por planilha (CSV):** passa a ler também apelido, plano de saúde (e qual), indicado por e todas as colunas acima, com os cabeçalhos da planilha da ABABAS (por exemplo "Endereço de e-mail", "Endereço - Logradouro", "Qual seu endereço no Instagram?"). Valor inválido não impede a inscrição: o campo é ignorado, com aviso na prévia. Quem já estava inscrito não é duplicado, mas tem o cadastro **complementado só nos campos vazios**.
  - **LGPD:** tipo sanguíneo e contato de emergência só a gestão lê, nunca na lista, no site público nem em e-mail; cada consulta fica na auditoria. O texto de privacidade ganhou as duas finalidades.
- **Jogo ao vivo no site:** nova opção em Associação › Página pública, "Mostrar o jogo ao vivo no site" (ligada por padrão). Desligada, o jogo em andamento aparece como agendado, sem placar, relógio, súmula parcial nem o bloco "Ao vivo agora"; ao encerrar, o resultado volta ao normal.

## 1.11.1 — Período escolhido ao criar a temporada

Sem migration.

- **Nova temporada:** o formulário ganhou o campo "Período da associação", já com o período que contém 1º de julho do ano da temporada (ou a opção de criar o período do ano). Um aviso fixo diz que **o período não pode ser alterado depois que a temporada é criada** e o botão mostra o destino ("Criar temporada no período 2027"). Não existe troca de período em temporada já criada.

## 1.11.0 — Fechar contas, valor pago a mais e diretoria só por período

Migrations: sim (3). Duas aditivas (`FechamentoDeContasDoPeriodo`, `ExcedenteRecebidoNoPagamento`) e uma **que apaga dados**: `RemoveDiretoriaDaPaginaPublica` remove a tabela `MembrosDaDiretoria` (a diretoria antiga da página pública). **Faça o backup antes do deploy** e cadastre a diretoria em Períodos › Diretoria: o site fica sem diretoria até lá.

- **Fechar contas do período** (Períodos › Balanço): depois de fechadas, ninguém lança, edita nem exclui despesas e comprovantes, e o período não é editado. Só a gestão reabre, com motivo registrado na auditoria. As receitas (pagamentos de inscrição) continuam entrando.
- **Valor pago a mais pelo link:** quando o link da Rede é pago depois de a anuidade já ter sido paga por outra inscrição, a ficha registra o devido e guarda o excedente à parte, com aviso, "Marcar resolvido" (com observação) e o total "A devolver" no balanço. O excedente não conta como receita.
- **Diretoria só por período:** removidos o campo antigo, o editor de cargos da página pública, o botão "Importar da página pública" e o fallback do site. O texto "Gestão" da página continua, mas só aparece no site junto com uma diretoria do período.

## 1.10.1 — Segurança dos pacotes, estorno da anuidade e comprovantes da despesa

Migration: sim (aditiva: tabela `ComprovantesDeDespesa`). No deploy, construir as imagens sem cache para trazer o runtime do ASP.NET corrigido.

- **Segurança:** pacotes do ASP.NET atualizados para 10.0.16 (CVE-2026-136581, negação de serviço), JWT 8.19.2 e `Microsoft.Bcl.Cryptography` 10.0.16.
- **Estorno da anuidade:** as outras fichas da pessoa no período que dependiam dela voltam a aguardar pagamento; o estorno é recusado se alguma já tem taxa paga ou se a pessoa está em equipe.
- **Link de pagamento:** o link ativo da anuidade serve a outra ficha da mesma pessoa no período; a ficha que deve anuidade e taxa do torneio não ganha link novo enquanto esse estiver ativo.
- **Data limite da taxa:** não vale para quem só quer se associar.
- **Despesas do balanço:** até 5 comprovantes por despesa (JPG, PNG ou PDF, até 5 MB), anexados ao lançar ou pela lista.

## 1.10.0 — Quadro de associados, diretoria e balanço do período

Migration: sim (aditiva: tabelas `CargosDoPeriodo` e `DespesasDoPeriodo`).

- **Quadro de associados** (Períodos › Associados): quem é associado no período, desde quando e por quais campeonatos; cada pessoa aparece uma vez.
- **Diretoria por período** (Períodos › Diretoria): cargos com a pessoa (um associado do período ou só o nome) e o mandato (em branco = as datas do período). "Copiar do período anterior" e "Importar da página pública" carregam a lista no editor, sem gravar. O site mostra a diretoria do período em andamento; sem diretoria em nenhum período, vale a lista antiga da página pública.
- **Balanço do período** (Períodos › Balanço): receitas (anuidades, taxas de torneio e cobrança final, pela data do pagamento; estornos não contam), despesas lançadas à mão (quadra, arbitragem, material, outros, com campeonato e referência do comprovante opcionais), resultado e saldo a receber; no período inteiro ou por campeonato (a anuidade fica de fora do filtro por campeonato); exporta CSV. Só a gestão vê.

## 1.9.0 — Períodos da associação e anuidade

Migration: sim (aditiva: tabela `PeriodosDaAssociacao`, período na temporada e valor de anuidade no pagamento). Cria um período por associação e ano (1º de janeiro a 31 de dezembro, anuidade R$ 300,00) e liga cada temporada ao seu período.

- **Período da associação** (o ano dela): datas livres, sem sobreposição, com a sua anuidade. Gestão: botão "Períodos" na associação; a temporada mostra o seu período e nasce no período escolhido ou no que contém o ano (criado sozinho se não existir). Duas edições do mesmo campeonato no mesmo período são aceitas.
- **Anuidade uma vez por período**: entrar num campeonato de associados torna a pessoa associada no período e cobra a anuidade; no segundo campeonato do mesmo período ela já é associada e paga só a taxa do torneio (se houver). Campeonato aberto não cobra anuidade nem cria vínculo.
- **Nada a pagar**: quem já é associado e entra num torneio sem taxa é efetivado na própria aprovação; pagar a anuidade numa ficha efetiva as outras fichas do período que ficaram sem nada a dever.
- A anuidade fica dentro do pagamento da taxa e não abate o valor final da ficha. Aparece na conta da ficha, nas mensagens de pagamento, no link da Rede, no financeiro e no site.
- **Migration de dados**: a taxa de temporadas de associados que ainda não receberam nenhuma taxa passa a ser a anuidade do período; as que já têm taxa paga ficam como estão (a taxa paga continua abatendo o valor final).
- Quadro de associados do período disponível na API (`GET associacoes/{id}/periodos/{periodoId}/associados`); a tela fica para a próxima versão.

## 1.8.0 — Pagamento online por link

Migration: sim (aditiva: tabelas `CobrancasOnline` e `ItensDeCobrancaOnline`, configuração de pagamento online na associação, data limite da taxa na temporada, item de origem no pagamento).

- **Link de pagamento (cartão ou Pix)** pela API da Rede (Itaú), com provedor trocável: a Rede é só um adaptador; há também um provedor de mentira para desenvolver e testar sem rede. Desligado por padrão, ligado por associação.
- **Gestão**: na ficha, "Cobrança online (cartão/Pix)…" gera o link da taxa ou do saldo (parcelas de 1x a 12x, validade de 1 a 15 dias), copia, consulta e cancela. Configuração em Pagamento da associação.
- **Baixa automática**: quando a Rede confirma, o sistema lança a taxa ou o saldo, sem duplicar; estorno do provedor estorna o saldo e avisa quando é a taxa. Opcional: sem baixa automática, a diretoria registra.
- **Taxa**: o link da taxa vai no e-mail de aprovação (se falhar, a aprovação segue sem link) e é refeito no lembrete se expirou. Nova **data limite para pagar a taxa** por temporada: o link vale até ela e, depois dela, não se gera link novo (a diretoria ainda registra à mão).
- **Site**: "Pagar online" na aba Parcelas e no detalhe da inscrição; a pessoa paga na página da operadora, sem dados de cartão no sistema.
- **Torneio aberto**: um só link pode cobrir a taxa de vários atletas da equipe (em "Ver atletas e taxas"); quando é pago, cada atleta é efetivado e entra no elenco.
- Convive com o Pix e o comprovante, que continuam funcionando.
- Configuração do ambiente: `PAGAMENTOS_PROVEDOR`, `REDE_CLIENT_ID`, `REDE_CLIENT_SECRET`, `REDE_PV` (no `.env`, nunca no Git).

## 1.7.0 — Financeiro da temporada

Migration: sim (aditiva: tabela `ComprovantesDePagamento`, colunas de comprovante em pagamentos, plano de pagamento e regras de atraso na temporada, `EnviadoPelaPessoa` e `ValorInformado` no comprovante).

- **Gestão**: nova tela **Financeiro da temporada** com resumo (recebido, a receber, previsto, em atraso), fichas com devido/pago/saldo, filtros e busca, e **extrato** de lançamentos com estorno.
- **Plano de parcelas**: a temporada define mês da 1ª parcela, número de parcelas e dia do vencimento; a cobrança final (valor final menos a taxa) é dividida em parcelas mensais, e cada pagamento quita as mais antigas em aberto. Sem multa nem juros.
- **Aviso de atraso nos jogos** (opcional, só diretoria): avisa quando um atleta com parcela vencida é relacionado; nunca impede de jogar.
- **Comprovante de pagamento**: anexo (JPG, PNG ou PDF, até 5 MB, só a diretoria vê) ao registrar taxa ou saldo, com aviso de arquivo repetido (SHA-256); repetir exige motivo, que vai para a auditoria.
- **Aba Por equipe** (torneio aberto): registra de uma vez a taxa de vários atletas da equipe com um comprovante só; cada atleta mantém a própria taxa e entra no elenco ao ser registrada.
- **Site**: nova aba **Minha conta › Parcelas** com a cobrança e as parcelas da pessoa e envio de comprovante. O comprovante enviado fica **a conferir** e não dá baixa; a diretoria o escolhe ao registrar o pagamento (selo "📎 a conferir" na ficha) e o site passa a mostrar "Pagamento registrado".

## 1.6.1 — menu de ações da ficha cabe na janela

Migration: não.

- **Gestão**: o menu "Ações ▾" da ficha passou a abrir do lado que tem mais espaço e a limitar a altura a esse espaço (rola por dentro), para que nenhum item fique fora da janela em telas baixas.

## 1.6.0 — aviso de pagamento (Pix, link externo e WhatsApp)

Migration: sim (aditiva: colunas `TipoChavePix`, `ChavePix` e `FavorecidoPix` em Associacoes e `LinkDePagamento` em Inscricoes).

- **Gestão**: nova tela **Associação › Pagamento** com a chave Pix da associação (tipo: CNPJ, CPF, e-mail, telefone ou chave aleatória; a chave é conferida pelo tipo) e o favorecido.
- **Gestão**: ao aprovar uma inscrição (ou uma associação) a diretoria pode colar um **link de pagamento** de plataforma externa, individual da ficha (só `https://`, até 500 caracteres). O link também é trocado ou removido em Ações › Link de pagamento…, e cada troca fica na auditoria.
- O e-mail de aprovação passa a trazer o valor da taxa, a chave Pix (com o tipo e o favorecido), o link da ficha e o pedido para enviar o comprovante à diretoria. Sem Pix e sem link, o e-mail sai como antes.
- **Gestão**: Ações › **Avisar por WhatsApp…** mostra a mesma mensagem (aprovação, lembrete de taxa, cobrança, taxa confirmada ou recusa) e abre o wa.me com o telefone da ficha; o envio é manual e fica registrado na auditoria. Ações › **Enviar aviso por e-mail…** reenvia a mensagem, mesmo em ficha feita pela diretoria.
- A baixa do pagamento continua manual (Registrar taxa / saldo). Não há pagamento online nesta versão.

## 1.5.0 — associado que não joga (só associação)

Migration: sim (aditiva: colunas `SoAssociacao`, `StatusAssociacao`, `MotivoRecusaAssociacao` e `AssociacaoRecusadaEm` em Inscricoes).

- **Gestão**: "Nova inscrição" ganha a opção **Só associação** (sem categoria e sem dados de atleta). A ficha passa pelo mesmo caminho das demais: aprovação, taxa de inscrição (a mesma da temporada) e efetivação; o processo termina aí, sem equipe e sem cobrança final.
- **Gestão**: na lista de inscrições a ficha aparece como "Só associação", tem filtro próprio no seletor de categorias, entra nas contagens e na exportação CSV, e o menu Ações oferece aprovar, recusar, desfazer, reabrir, taxa, descontos e **Incluir em categoria…** (só a diretoria; a taxa já paga é aproveitada).
- **Site**: o assistente de inscrição pergunta "Quero jogar" ou "Quero apenas me associar" (não aparece em torneio aberto nem para quem já tem inscrição na temporada). "Minhas inscrições" mostra a associação e a sua situação.
- A associação é por temporada; quem já tem uma ficha só de associação ativa não faz inscrição em categoria pelo site (a diretoria inclui). Gerar cobranças ignora as fichas sem categoria.

## 1.4.0 — apelido e descontos individuais (ABABAS CAMP)

Migration: sim (aditiva: coluna `Apelido` em Pessoas, coluna `ValorDescontoIndividual` em Inscricoes e as tabelas `TiposDeDescontoIndividual` e `DescontosIndividuais`).

- **Apelido** (opcional): preenchido na inscrição pelo site (passo "Seus dados"), em "Nova inscrição" e em "Corrigir dados da ficha". Aparece só na lista de inscrições da gestão, no formato Nome “Apelido”, e entra na busca; não vai para a súmula, o placar nem páginas públicas.
- **Gestão**: em "Taxa e descontos" da temporada, novos **tipos de desconto individual** (percentual ou valor fixo, com teto opcional). O ABABAS CAMP é um tipo (25%, teto R$ 200,00) aplicado sobre o total das categorias já com o desconto por combinação.
- **Gestão**: menu "Ações ▾ › Descontos…" da ficha aplica ou remove descontos (tipo cadastrado ou valor livre, com observação). Entram no cálculo ao gerar as cobranças e, se a ficha já tem cobrança, ela é recalculada na hora; o sistema recusa se a ficha já pagou mais que o novo valor final.
- Os descontos somam com os de combinação e indicação, sem passar do total; mudar ou apagar um tipo não altera descontos já dados.


## 1.3.1 — lista de inscrições e menu de ações mais claros

Migration: não.

- **Gestão**: a lista de inscrições da temporada (computador) ficou em 4 colunas, com avatar, etiquetas de vínculo e origem, faixa colorida pela situação da ficha, cada categoria em um cartão com Aprovar/Recusar, e o saldo em destaque com barra de pagamento.
- **Gestão**: o menu "Ações" da ficha agora tem grupos (Cadastro, Financeiro, Pedidos), etiqueta "Administrador" nos itens restritos e "Desfazer aprovação" em vermelho.
- **Gestão**: o card de cada temporada, na página do campeonato, mostra o ano em destaque, faixa colorida pela situação, "encerram em N dias" / "termina em N dias", datas rotuladas (inscrições e competição) e a ação principal em destaque ao lado de "Detalhes".

## 1.3.0 — jogador coringa só quando a temporada usa

Migration: sim (aditiva: coluna `UsaCoringa` em Temporadas, desligada por padrão).

- **Gestão**: nas "Regras de jogo" da temporada, nova opção "Usar jogador coringa" (desligada por padrão).
- **Árbitro**: na preparação da súmula, a coluna do coringa (e o aviso de que ele deve ser o mais velho) só aparece quando a temporada usa coringa. Com a opção desligada, a API também recusa um coringa na relação.
- **Atenção**: temporadas que já usavam coringa precisam ligar a opção em "Regras de jogo" (o Torneio de Verão de jan/2027, por exemplo).

## 1.2.0 — notícias da associação

Migration: sim (aditiva: tabela nova `Noticias`; não altera dados existentes).

- **Gestão**: na associação, o botão "Notícias" abre a lista (rascunho ou publicada) e o editor: título, resumo, imagem de capa opcional (JPG, PNG ou WebP, até 2 MB) e texto com negrito, itálico, título, listas e links. Publicar, despublicar, editar e excluir.
- **Site**: nova página "Notícias" (`/noticias`), a página de cada notícia e o bloco "Últimas notícias" na página inicial. Só notícia publicada aparece.
- **Segurança**: o texto é limpo no servidor antes de guardar (só a formatação acima; sem script, estilo, imagem ou evento; links só http, https e mailto). A capa é conferida pelo conteúdo do arquivo e fica no banco, junto do backup. Cada associação só vê e edita as suas notícias.
- **API pública**: três rotas novas, somente leitura e sem dado pessoal (lista, notícia e capa).

## 1.1.2 — situação das inscrições coerente no site

Migration: não.

- **Site**: em "Campeonatos" e no cabeçalho de cada campeonato, "Inscrições abertas" só aparece quando as inscrições estão habilitadas e hoje está dentro do período (mesmo critério da página inicial). Fora disso, o selo diz "Inscrições fechadas no momento".
- **API pública**: temporadas passam a informar `inscricoesAbertasAgora`.

## 1.1.1 — placar na coluna Jogo do site

Migration: não.

- **Site**: na lista de jogos do campeonato, a coluna "Placar" saiu e o placar aparece na coluna "Jogo" (`Time A 58 × 60 Time B`). Jogos que não começaram mostram só `Time A × Time B`; o horário fica na coluna "Data".

## 1.1.0 — desconto por indicação

Migration: sim (aditiva: 2 colunas em Temporadas, 3 em Inscricoes, índice e chave estrangeira; não altera dados existentes).

- **Gestão**: a temporada ganha o bloco "Desconto por indicação" (desligado por padrão): percentual por indicação e teto (ex.: 10% por indicação, até 30%).
- **Gestão**: em cada inscrição, o menu "Indicação" vincula quem indicou; a listagem mostra quem indicou e quantas indicações valem. Também dá para informar na nova inscrição.
- **Site**: na inscrição, campo opcional "Quem indicou você?" (só quando a temporada tem o desconto).
- **Regras**: a indicação só conta depois que o indicado pagar a taxa e tiver categoria efetivada; o desconto incide sobre o total das categorias menos o desconto por combinação e soma com ele; sem auto-indicação, um indicador por pessoa, indicador da mesma temporada. Vale ao gerar/recalcular as cobranças.

## 1.0.8 — cartões de listagem no celular

Migration: não.

- **Gestão**: nos cartões de associações, de campeonatos da associação e de temporadas do campeonato, o nome aparece inteiro e os botões ficam numa linha própria embaixo (até 700px de largura).
- **Gestão**: a seta `›` que abria o detalhe nessas três listas virou o botão "Detalhes".
- **Gestão**: corrigido o espaço em branco grande no cartão da associação no celular (defeito da 1.0.7).

## 1.0.7 — cartão da associação em telas médias

Migration: não.

- **Gestão**: no cartão da associação, em telas de uns 700 a 900px, o nome deixa de ficar espremido: os botões descem para uma linha própria quando não cabem ao lado.

## 1.0.6 — ajustes na listagem de inscrições

Migration: não.

- **Gestão**: na listagem de inscrições do computador, o botão passa a dizer só "Registrar taxa" (o valor fica na dica) e a última coluna se chama "Ações".

## 1.0.5 — desligar atleta do elenco

Migration: sim (3 colunas novas e opcionais em Atletas; não altera dados existentes).

- **Gestão**: na tela de equipes, quem já jogou pode ser **desligado** (saiu do campeonato): sai das listas de relacionar do mesário, da página pública e do elenco ativo (não conta no máximo), mas o histórico das súmulas fica. Pede motivo, aceita observação e dá para **religar**. A cobrança e o pagamento não mudam.

## 1.0.4 — reabrir inscrições e cobranças das fichas novas

Migration: não.

- **Gestão**: botão "Reabrir inscrições" na temporada com inscrições encerradas (volta para "Inscrições abertas"; não vale depois de gerar a tabela de jogos).
- **Gestão**: "Gerar cobranças", com cobranças já geradas, pergunta se calcula só as fichas sem cobrança (as demais ficam como estão) ou todas.
- **Gestão**: card "Categorias da temporada" refeito para o celular.
- **Implantação**: `implantar.sh` grava SISMASTER_VERSAO e SISMASTER_COMMIT no `.env` (um `docker compose up` manual não volta a mostrar "desenvolvimento (local)`).

## 1.0.3 — telas no celular (continuação)

Migration: não.

- **Gestão**: inscrições para aprovação redesenhadas para o celular (cartões, busca e abas fixas, menu de ações, paginação,
  botão de voltar ao topo). Categorias, locais, equipes inscritas, temporada, fase e jogos da temporada passam a mostrar
  cartões e filtros recolhidos no celular. O desktop não muda.
- **Site público**: lista de jogos do campeonato em cartões no celular, links do rodapé mais fáceis de tocar.

## 1.0.2 — telas no celular

Migration: não.

- **Site público**: cabeçalho no celular com logo e botão de conta na primeira linha e os links do menu numa linha própria
  (antes quebravam em várias linhas).
- **Gestão**: filtros de Usuários, botões do cartão da associação e tabelas de temporada e fase passam a caber na tela do
  celular (quebram de linha ou rolam na horizontal dentro do cartão).

## 1.0.1 — endurecimento de segurança

Migration: não.

- **Telas da mesa**: nomes de atleta e de equipe passam a ser escapados antes de entrar na tela (antes, um nome com HTML rodava no
  navegador do mesário). O cadastro também recusa `<`, `>` e endereços de internet nesses nomes.
- **Endereço real do cliente**: o limite de tentativas de login e de convites passa a contar por pessoa (antes era um balde único para
  todos, atrás do proxy). Limite geral de requisições por endereço no nginx.
- **Convites de equipe**: limite por conta de equipes e de convites por hora e um reenvio por convite a cada 10 minutos.
- **Senha temporária**: só serve para trocar a senha; o resto da API responde 403 até a troca.
- **Sessão**: a renovação do token para depois de 12 horas de sessão (`JwtSettings:HorasMaximasDeSessao`).
- **Login**: conta desativada só é revelada a quem acerta a senha; o tempo de resposta não denuncia e-mail inexistente. E-mails vão
  mascarados nos logs.
- **Navegador**: HSTS (no Caddy) e Content-Security-Policy (no nginx).
- **Administrador de associação**: editar um árbitro não apaga mais os vínculos dele com outras associações.
- **Dependências**: Next.js 16.5.0, react-router 7.18.7 e `System.Security.Cryptography.Pkcs` 10.0.15 (falhas de segurança conhecidas).
- **Operação**: `implantar.sh` recusa `DOMINIO=":80"` (HTTP puro) sem `SISMASTER_PERMITIR_HTTP=1`; backup pode ser criptografado
  (`BACKUP_SENHA_ARQUIVO`); `criar-usuarios-sql.sh` e variáveis `DB_USUARIO`/`DB_SENHA` para as APIs não usarem o `sa`.
  Passo a passo em `docs/seguranca.md`.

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
