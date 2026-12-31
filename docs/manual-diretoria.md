# Manual da diretoria

Guia da **Gestão** (`/admin`) para a diretoria: do cadastro da associação à classificação, passando por inscrições, pagamentos e comunicação com os associados. A operação do jogo pela mesa e pela arbitragem fica em outro manual.

Cada perfil vê só o que pode (e uma mesma conta pode ter vários perfis, escolhidos ao entrar, veja a seção 5): o **Administrador** vê todas as associações; o **Administrador de associação**, só as dele. Os nomes e valores das telas deste manual são exemplos fictícios.

![Lista de associações: o ponto de partida da Gestão, com o menu lateral à esquerda](manual/telas/01-lista-de-associacoes.png)
*Lista de associações: o ponto de partida da Gestão, com o menu lateral à esquerda*

### Menu lateral

O **menu lateral** (no celular, o botão **☰ Menu**) fica sempre à esquerda: **Início** (a lista de associações e o painel *Hoje*), **Usuários e perfis**, **Logs** e, só para o Administrador, **Acessos ao site** e **Cobrança do sistema**. O menu do seu nome (canto superior) ficou só com a conta: **Minha conta e senha**, **Trocar perfil** (quando você tem mais de um) e **Sair**.

Dois números aparecem no menu, e somem quando zeram:

- **Início**: pedidos de inscrição esperando análise, nas suas associações.
- **Logs** (só Administrador): erros do sistema nas últimas 24 horas. Cinza quando são poucos, laranja a partir de 10.

## 1. Preparar a temporada

1. **Associação** > **Categorias**: cadastre as categorias (nome, idade mínima, sexo, se aceita atleta abaixo da idade mínima, mínimo de períodos em quadra e fora para o rodízio).
2. **Associação** > **Locais**: os ginásios onde os jogos acontecem.
3. **Associação** > **Página pública** e **Textos legais**: o que aparece no site (quem somos, diretoria, contato) e os dados da controladora para a política de privacidade. Preencha o CNPJ, o endereço, o encarregado de dados e o foro.
4. Crie o **campeonato** e a **temporada** (ano e datas das inscrições). Na temporada, escolha as categorias, defina a **taxa de inscrição** e o **valor de cada categoria** (e descontos por combinação, se houver). Veja a seção *Taxa e descontos* abaixo.
5. **Associação** > **Pagamento**: cadastre a **chave Pix** (tipo da chave, chave e favorecido). Ela entra nas mensagens de aprovação e de cobrança. Sem chave, a mensagem sai sem a parte do Pix. O pagamento por link (cartão e Pix) é configurado na mesma tela; veja a seção *Pagamento online por link*.
6. Abra as inscrições (interruptor "Inscrições habilitadas", na aba **Datas e inscrições** da temporada). Elas aparecem no site público dentro das datas.

![Tela da associação, com os atalhos agrupados em blocos](manual/telas/02-associacao.png)
*Tela da associação, com os atalhos agrupados em blocos*

A tela da associação agrupa os atalhos em quatro blocos: **Competição** (Períodos, Categorias, Locais), **Comunicação** (Página pública, Notícias, Mailing), **Financeiro e jurídico** (Pagamento, Textos legais, Pedidos de correção) e **Zona de cuidado** (Desativar ou Ativar a associação, longe do **Editar dados** para não ser clicado sem querer).

![Categorias da associação](manual/telas/03-categorias.png)
*Categorias da associação*

![Locais (ginásios) dos jogos](manual/telas/04-locais.png)
*Locais (ginásios) dos jogos*

### A tela da temporada: abas

A tela da temporada mantém no alto as **etapas** (Inscrições abertas → Inscrições encerradas → Em andamento → Encerrada) e o quadro *Antes de avançar*. Abaixo ficam cinco **abas**: **Andamento** (os números e atalhos de cada etapa), **Datas e inscrições** (datas e o interruptor de inscrições), **Regras de jogo** (quarto, prorrogação, elenco, coringa), **Financeiro** (taxa, plano de parcelas, aviso de atraso, bonificação, indicação e cobranças) e **Categorias e descontos** (valor e composição de idade de cada categoria, descontos por combinação).

Cada bloco continua com o seu botão **Salvar**. Quando você edita algo e troca de aba sem salvar, a aba ganha um **ponto laranja (•)** de lembrete; o que foi digitado não se perde, mas só vale depois de salvar.

![Temporada, aba Financeiro: taxa, plano de parcelas, aviso de atraso, bonificação, indicação e cobranças](manual/telas/12b-temporada-aba-financeiro.png)
*Temporada, aba Financeiro*

Observação sobre os dois "estados" de inscrição: a *etapa* "Inscrições abertas" é o passo a passo; o *interruptor* "Inscrições habilitadas/desabilitadas" decide se novas fichas entram. Com a etapa aberta e o interruptor desligado, a tela avisa: "inscrições abertas · novas fichas não estão sendo aceitas".

### Taxa e descontos

![Tela da temporada, com as categorias e os atalhos de inscrições, financeiro e jogos](manual/telas/12-temporada.png)
*Tela da temporada, com as categorias e os atalhos de inscrições, financeiro e jogos*

![Taxa de inscrição e descontos](manual/telas/16-taxa-e-descontos.png)
*Taxa de inscrição e descontos*

Na tela **Inscrições** da temporada, a faixa no alto ("Inscrições habilitadas/desabilitadas") tem o menu **Ações da temporada**, com **Financeiro**, **Taxa e descontos**, **Valores das categorias**, **Gerar cobranças** (ou **Recalcular cobranças**, depois de geradas) e **Habilitar/Desabilitar inscrições**. Com a temporada encerrada, **Taxa e descontos** e **Valores das categorias** ficam desabilitados.

A tela de Inscrições também ficou mais enxuta: os textos explicativos e os valores por categoria ficam recolhidos (abra em **Como funciona** e **Ver valores por categoria**), e os cartões de totais (**Pendentes de análise**, **Aguardando pagamento**, **Efetivada**, **Recusada**) servem de filtro: clique para filtrar e use **Mostrar todas as fichas** para voltar. A barra de aprovação em lote ganha destaque quando há fichas marcadas.

**Taxa e descontos** reúne a taxa de inscrição e os três tipos de desconto:

- **Por combinação de categorias**: percentual ou valor, para quem se inscreve em certas categorias juntas.
- **Por indicação**: percentual, só existe se a temporada tiver percentual de indicação maior que zero. Vincule quem indicou em **Ações > Indicação**.
- **Individual**: cadastre os **tipos** (por exemplo, ABABAS CAMP, 25% com teto de R$ 200,00) na seção *Tipos de desconto individual*. Cada tipo é percentual (com teto opcional) ou valor fixo. O desconto individual incide sobre o total das categorias já com o desconto por combinação. Mudar ou apagar um tipo não altera descontos já dados.

Os descontos somam, sem passar do total. Para dar um desconto a uma pessoa, use **Ações > Financeiro > Descontos…** na ficha: escolha um tipo cadastrado ou informe um valor livre, com observação. Se a ficha já tem cobrança, ela é recalculada na hora; o sistema recusa se a pessoa já pagou mais que o novo valor final.

## 2. Inscrições

![Lista de inscrições da temporada](manual/telas/13-inscricoes.png)
*Lista de inscrições da temporada*

Cada pessoa se inscreve pelo site (ou a diretoria cadastra em **+ Nova inscrição**, ou importa uma planilha). Na tela **Inscrições** da temporada:

- **Aprovar ou recusar por categoria.** Se a idade ou o sexo fogem do esperado, o sistema avisa e pede uma justificativa para aprovar mesmo assim. A recusa exige o motivo, que a pessoa vê no site; quem se inscreveu pelo site recebe e-mail a cada aprovação, recusa e pagamento confirmado. Nas fichas feitas pela diretoria o aviso é opcional: marque **Avisar a pessoa por e-mail** na janela (o e-mail do cadastro pode estar desatualizado).

![Janela de aprovação da inscrição (aqui, sem o pagamento online ligado)](manual/telas/15-aprovar-inscricao.png)
*Janela de aprovação da inscrição (aqui, sem o pagamento online ligado)*

  Com o **pagamento online ligado**, a janela não pede o link: ela avisa que o link de pagamento será gerado sozinho na mensagem de pagamento da ficha (e-mail de aprovação, aviso por WhatsApp ou lembrete). Sem o pagamento online, a janela traz o campo para colar um link individual.

- **Registrar a taxa.** Com a taxa paga, os pedidos aprovados viram *Efetivada* e a pessoa é **Associada naquela temporada**: a associação vale por temporada, então a lista mostra "Associado na temporada" ou "Não associado na temporada", e a pessoa vê isso em Minha conta > Associação. Estorne um pagamento errado em **Ações > Ver / estornar pagamentos** (com motivo; o lançamento fica no histórico).
- **Só associação.** Quem quer ser associado sem jogar não tem mais ficha de inscrição: o pedido fica em **Associados do período**, na seção **Pedidos de associação** (a diretoria cadastra ali, ou a pessoa pede pela página **Associe-se** do site). A diretoria aprova, a pessoa paga a anuidade (pelo link de pagamento online ou com o pagamento registrado pela diretoria) e passa a ser associada, sem equipe e sem taxa de torneio. Quem se inscreve em campeonato de associados continua se associando pela própria ficha.
- **Apelido** (opcional): aparece na lista no formato Nome “Apelido” e entra na busca. Não vai para súmula, placar nem páginas públicas.
- **Corrigir dados** da ficha (altura, peso, posição, apelido, plano, e-mail, telefone) em **Ações**. Nome, CPF, nascimento e sexo só o Administrador corrige diretamente, em **Corrigir identificação** (fica na auditoria). Quando é a **própria pessoa** que pede a correção de nome, nascimento ou sexo, o pedido cai em **Pedidos de correção** (veja a seção 5).
- **Desfazer aprovação** e **Reabrir pedido recusado** ficam em **Ações**. Quem já está em equipe precisa sair dela antes.
- **Cadastro duplicado?** O Administrador usa **Ações > Unir cadastro duplicado**, informando o CPF do duplicado: as fichas e a conta do site passam para o cadastro principal e o duplicado é apagado. Não desfaz; fica na auditoria.
- **Conta criada com outro e-mail?** O Administrador usa **Ações > Autorizar ligação com conta do site**, informando o e-mail da conta. Quando a pessoa entrar nessa conta (e-mail confirmado) e digitar o CPF certo, o cadastro é ligado a ela, sem mudar nenhum dado. A autorização some depois de usada e pode ser cancelada (e-mail em branco).
- A coluna da pessoa mostra se a inscrição veio do **Site** (com o protocolo, por exemplo 2027-0142) ou da **Diretoria**, e se a conta do site está ligada.
- **Exportar** gera a lista em planilha (CPF e contato só saem se você marcar; cada exportação fica registrada).
- **Avisar a pessoa sobre o pagamento.** O menu **Ações** da ficha é dividido em *Cadastro*, *Campeonato*, *Financeiro*, *Avisar* e *Pedidos*. Em **Financeiro > Link de pagamento…** informe o link individual da ficha (plataforma externa, só https://); também dá para colocá-lo na janela de aprovação. Em **Avisar**:

![Menu Ações da ficha, dividido em Cadastro, Campeonato, Financeiro, Avisar e Pedidos](manual/telas/14-inscricoes-menu-acoes.png)
*Menu Ações da ficha, dividido em Cadastro, Campeonato, Financeiro, Avisar e Pedidos*

  - **Avisar por WhatsApp…** abre o WhatsApp com a mensagem pronta (inscrição recebida, aprovação, lembrete de taxa, cobrança ou recusa) para você enviar; exige telefone na ficha. O envio é manual, feito por você, e fica registrado na auditoria.
  - **Enviar aviso por e-mail…** envia a mesma mensagem por e-mail. A opção **Inscrição recebida (protocolo)** reenvia o e-mail de confirmação da inscrição (com o número do protocolo), útil quando o primeiro voltou ou não chegou. Confirme antes se o e-mail da ficha está certo (**Corrigir dados**).

  A mensagem é a mesma nos dois canais: valor, chave Pix da associação e o link da ficha, se houver. O aviso não dá baixa: o pagamento continua sendo registrado por você.
- Depois de encerrar as inscrições, **Gerar cobranças** (menu **Ações da temporada**) calcula o total por pessoa (categorias menos descontos) e o saldo em aberto; registre os pagamentos do saldo na ficha.

### Financeiro da temporada

![Financeiro da temporada: resumo, fichas e extrato](manual/telas/17-financeiro.png)
*Financeiro da temporada: resumo, fichas e extrato*

Na temporada, **Financeiro da temporada** mostra o dinheiro em um só lugar:

- **Resumo:** recebido, a receber, cobrança final prevista e quem está em atraso.
- **Fichas:** devido, pago e saldo de cada pessoa, com filtros (em aberto, quitadas) e busca por nome, apelido ou CPF. Cada ficha mostra **uma ação à vista** (por exemplo, **Registrar pagamento**); **Parcelas** (quando há plano), **Parcelar…**, **Pagamentos** e **Recalcular cobrança…** ficam no menu **Mais**. A situação mostra só "Atrasada" quando há atraso, e o plano aparece em uma linha ("Da temporada · 3x · dia 10").
- **Extrato:** cada lançamento com quem registrou e quando. O estorno aparece em vermelho, com o motivo, e nunca apaga o lançamento nem o comprovante.
- **Por equipe** (só em torneio aberto): a diretoria registra de uma vez a taxa de vários atletas da equipe, com **um comprovante só**. Cada atleta continua com a própria taxa e entra no elenco quando ela é registrada; o pagamento da equipe é só um jeito de lançar várias taxas juntas.

**Plano de parcelas.** Na temporada, defina o mês da 1ª parcela, o número de parcelas e o dia do vencimento. A taxa de inscrição é paga à vista; o que sobra do valor final é dividido em parcelas mensais. Cada pagamento do saldo quita as parcelas mais antigas em aberto (pagar adiantado quita as seguintes). A ABABAS não cobra multa nem juros. Em **Regras de atraso** dá para ligar o **aviso nos jogos**: quando um atleta com parcela vencida há mais de N dias é relacionado, a diretoria vê um aviso. O aviso é só para a diretoria e **nunca impede de jogar**.

![Parcelas de uma ficha: paga, atrasada e a vencer](manual/telas/18-financeiro-parcelas.png)
*Parcelas de uma ficha: paga, atrasada e a vencer*

**Comprovante de pagamento.** Ao registrar a taxa ou o saldo, anexe o comprovante (JPG, PNG ou PDF, até 5 MB; só a diretoria vê). Se o mesmo arquivo já foi usado em outro pagamento, o sistema avisa e só registra com um **motivo** (fica na auditoria), por exemplo um Pix que cobre duas pessoas.

**Comprovante enviado pela pessoa.** Em **Minha conta > Parcelas** no site, a pessoa vê as parcelas e envia o comprovante de um pagamento. Ele **não dá baixa**: aparece na ficha como **📎 a conferir**. Para registrar, abra o pagamento da ficha e escolha o arquivo em *Enviado pela pessoa pelo site, a conferir*. Depois disso o site mostra "Pagamento registrado".

### Pagamento online por link (cartão ou Pix)

Convive com o Pix e o comprovante e fica **desligado** até a associação ligar. Cada associação tem a **própria conta** em um provedor (**Rede**, **Stone** ou **Asaas**): as chaves são digitadas na tela da associação, guardadas criptografadas e nunca aparecem de novo.

![Pagamento da associação: chave Pix e contas nos provedores (Rede, Stone e Asaas, simulador e produção)](manual/telas/07-pagamento-da-associacao.png)
*Pagamento da associação: chave Pix e contas nos provedores (Rede, Stone e Asaas, simulador e produção)*

![Configuração do pagamento online (link)](manual/telas/07b-pagamento-online.png)
*Configuração do pagamento online (link): formas, máximo de parcelas de cada tipo, validade e baixa automática*

![Bloco da Asaas: chave de API por ambiente e o endereço e o token dos avisos (webhook)](manual/telas/07c-pagamento-asaas.png)
*Bloco da Asaas: chave de API por ambiente e o endereço e o token dos avisos (webhook)*

- **Provedor de pagamento (conta da associação)**: informe as credenciais do provedor (na Rede: Client ID, Client secret e PV; na Stone: chave secreta; na Asaas: chave de API da conta, que começa com `$aact_hmlg_` no simulador e `$aact_prod_` em produção). Cada provedor tem dois ambientes guardados lado a lado: **Simulador (testes)** e **Produção (dinheiro de verdade)**. Use **Testar conexão** para conferir as credenciais.
- **Provedor em uso e ambiente em uso**: escolha quem gera os novos links. Ao passar para **Produção** o sistema pede uma confirmação, porque os links cobram de verdade. No simulador a página de pagamento pode não abrir (é limitação do ambiente de testes do provedor); a página real só se confere em produção, com um link de valor pequeno.
- **Trocar de provedor** não apaga as chaves do anterior. Se há links abertos, escolha entre **deixar vencerem sozinhos** (recomendado: quem recebeu o link ainda paga e o sistema segue acompanhando) e **cancelar agora**.
- **Pagamento online (link)**: ligue o recurso e defina as formas (cartão/Pix), o **máximo de parcelas de cada tipo de cobrança** (de 1 a 12: **taxa de associação**, **taxa de torneio** e **custos finais**), a validade padrão do link (1 a 15 dias), se a própria pessoa pode gerar o link no site e se a baixa é automática.
- **Gerar na ficha**: ⋯ › **Cobrança online (cartão/Pix)…**; escolha taxa ou saldo, parcelas e validade, e copie o link para enviar. Dá para consultar o pagamento na hora ou cancelar o link.
- **Taxa de inscrição**: o link da taxa é gerado quando a mensagem de pagamento é montada (e-mail de aprovação, aviso por WhatsApp, lembrete). Há **um link ativo por ficha**, reaproveitado até vencer; para gerar outro, cancele o anterior. Em **Taxa e descontos** há a **data limite para pagar a taxa**: o link nunca passa dela e, depois dela, não sai link novo (você ainda registra o pagamento à mão).
- **Baixa**: paga pelo link, o sistema lança o pagamento sozinho (se a baixa automática estiver ligada) e o extrato mostra a origem. A situação do link é atualizada pelo sistema de tempos em tempos ou pelo botão de atualizar. Se algo não couber (taxa já paga, por exemplo), o link mostra um aviso em vermelho para você conferir.
- A pessoa paga na página da operadora; os dados do cartão nunca passam pelo sistema.

**Parcelas no cartão.** Cada tipo tem o seu máximo na associação, e na **temporada** dá para definir outro máximo para a taxa de torneio e para os custos finais (o da associação vale quando a temporada não define). Na ficha, o seletor de parcelas respeita o máximo do que está sendo cobrado. O link que o sistema gera sozinho (aprovação, lembrete por e-mail e aviso por WhatsApp) sai com o **máximo do tipo**: a pessoa escolhe de 1x até esse máximo na página de pagamento, que **abre com o máximo já marcado**. Se a associação prefere à vista, deixe o máximo em 1x.

**Asaas (só cartão).** A Asaas cobra apenas por cartão de crédito; o Pix continua sendo pago direto à associação. O dinheiro das parcelas cai na conta **mês a mês**, e a Asaas desconta uma taxa que cresce com o número de parcelas (confira a da sua conta). O bloco da Asaas em **Pagamento da associação** traz o **endereço e o token dos avisos (webhook)**, que você cadastra uma vez no painel da Asaas (Integrações, Webhooks, para Cobranças, marcando todos os eventos de cobrança, inclusive o de estorno). O aviso só serve para o sistema consultar a Asaas na hora; sem ele, a consulta automática acompanha o pagamento de tempos em tempos.

**Estornar um pagamento no cartão.** No link pago pela Asaas, o botão **Estornar no cartão…** (na ficha e na equipe) pede o motivo e devolve **todas as parcelas** à pessoa; não dá para desfazer, e o estorno pode levar dias para aparecer na fatura dela. Para uma **taxa**, a ordem certa tem dois passos: **1)** Estornar no cartão (devolve o dinheiro) e **2)** em **Ver / estornar pagamentos** na ficha, estornar o lançamento (a ficha volta a pendente). O sistema não faz o passo 2 sozinho, porque estornar a taxa tira a pessoa da efetivação e da equipe; enquanto ele não for feito, a ficha fica com a etiqueta **Estorno no cartão: acertar a taxa** (no Financeiro e em Inscrições), que some quando o lançamento é estornado. Nos **custos finais** o lançamento sai sozinho quando a Asaas confirma o estorno. Atenção: **Ver / estornar pagamentos** sozinho só acerta a ficha e **não devolve o dinheiro**; e **Desfazer aprovação** também não estorna nada.

**De onde veio a baixa.** Na janela do link, abaixo das datas, aparece **Baixa feita por…** (e, no estorno, **Estorno conhecido por…**): *aviso da Asaas* (com o nome do evento, por exemplo PAYMENT_CONFIRMED), *consulta automática* (a conferência que o sistema faz de 15 em 15 minutos) ou *consulta manual* (o botão de consultar pagamento). Se as baixas começarem a vir só da consulta automática, os avisos da Asaas pararam de chegar: confira o webhook no painel dela. Links anteriores a esta função não mostram a origem.

## 2B. Torneio aberto e equipes inscritas

Na temporada, o campo **Público do campeonato** pode ser **Aberto (qualquer pessoa)**: participar **não cria vínculo de associado** (a pessoa aparece como *Participante*). Em campeonato aberto, o site pergunta se a pessoa é **responsável por uma equipe** ou quer jogar **sem equipe** (inscrição individual, como sempre).

Fluxo da equipe, na tela **Equipes inscritas** (cartão na temporada):

![Equipes inscritas: aprovar, recusar e registrar a taxa dos atletas](manual/telas/19-equipes-inscritas.png)
*Equipes inscritas: aprovar, recusar e registrar a taxa dos atletas*

1. O responsável inscreve a equipe pelo site (de 5 a 15 atletas) e cada atleta recebe um e-mail com um link pessoal, válido por 14 dias, para confirmar os dados e as autorizações. Menores de 18 anos não entram por aqui: a diretoria os inscreve, com a autorização do responsável legal.
2. Com pelo menos 5 atletas confirmados, **Aprovar** a equipe (ou **Recusar**, com o motivo, que o responsável vê). Aprovar não cobra nada e cria a equipe, ainda sem elenco. Se algum atleta estiver fora da idade ou do sexo da categoria, o sistema pede uma justificativa.
3. **Ver atletas e taxas**: marque os atletas cuja taxa foi recebida e use **Registrar taxa dos selecionados**. Cada um fica *Efetivado* e **entra no elenco da equipe sozinho**; a equipe não espera os outros. Quem pagou antes da aprovação, ou confirmou o convite depois dela, entra do mesmo jeito.
4. Atleta que se inscreveu sozinho continua na tela **Inscrições**; depois de efetivado, você o coloca em uma equipe pela tela **Equipes**.

Enquanto as inscrições estão abertas, a equipe criada na aprovação só muda pelo responsável (adicionar, reenviar convite, remover quem não confirmou). Não dá para voltar a temporada para *Só associados* se já há equipe inscrita.

## 3. Equipes, fases e jogos

1. **Equipes**: crie as equipes e coloque os atletas efetivados. Trocar um atleta de equipe mantém o histórico das súmulas.
2. **Fases**: monte as fases (tabela, grupos, mata-mata) e encerre o cadastro de fases para gerar a tabela de jogos.
3. **Jogos**: acompanhe, remarque e imprima a agenda. O sistema bloqueia dois jogos no mesmo local com menos de 90 minutos de intervalo e na mesma equipe; atleta em duas equipes só gera aviso.
4. **W.O.**: pode ser aplicado e desfeito com motivo (tudo fica no histórico da auditoria).

## 4. Durante e depois do jogo

O jogo em si é operado pela mesa (veja o manual da mesa e da arbitragem). A diretoria cuida do que vem antes e depois:

- **Importa a súmula do FIBA LiveStats** (Tela de importação, por código do jogo), quando for o caso. A conferência bloqueia a importação se algo não bate.
- **Reabre uma súmula encerrada** por engano, com motivo.
- **Faltas técnicas e desqualificantes**: a técnica dada a quem está no banco durante o jogo vai ao **treinador** e não conta como falta do jogador nem da equipe (no intervalo, a mesa pode lançá-la ao jogador). A **falta desqualificante** tira o jogador do jogo e aparece como **D** na página pública do jogo, com a linha "Banco (treinador)". O sistema **ainda não suspende** automaticamente do jogo seguinte quem foi desqualificado (o regulamento da FBBM prevê); a diretoria acompanha pela súmula.
- **Assistência, rebote, tempo em quadra e +/-**: a mesa liga a assistência à cesta e o rebote ao erro; a página pública do jogo mostra as colunas MIN e +/-.
- **Classificação**: atualiza sozinha ao encerrar cada jogo e avança as fases. O site público mostra jogos, resultados e classificação.

## 5. Contas e acessos

![Usuários da equipe, em tabela](manual/telas/23-usuarios.png)
*Usuários da equipe, em tabela*

- **Usuários**: a lista é uma tabela (nome, e-mail, perfis, associações, último acesso e situação), que se ordena clicando nos títulos. À mostra fica **Editar** (ou **Reativar**, para quem está desativado); **Redefinir senha**, **Desbloquear** e **Desativar** ficam no menu **⋯** de cada linha. Quem ainda não definiu a senha aparece como "aguardando 1º acesso". O Administrador cria as contas da equipe e define os acessos. Ao salvar, a pessoa recebe por e-mail um link (vale 3 dias) para definir a própria senha; ninguém vê a senha. O Administrador de associação também cria e edita contas, mas só as de **Árbitro** da própria associação.
- **Vários perfis na mesma conta**: uma pessoa usa **um só e-mail** para tudo. Em **Usuários**, o perfil é uma lista de caixas de marcar: *Administrador*, *Administrador de associação*, *Árbitro* e *Transmissão* (as associações são pedidas quando o perfil não é o de Administrador). O perfil de **Jogador** não se marca aqui: a própria pessoa o ativa no site (**Ativar perfil de Jogador**) e a lista mostra "· Jogador" ao lado dos perfis da equipe.
  ![Novo usuário: perfis em caixas de marcar](manual/telas/25-novo-usuario-perfis.png)
*Novo usuário: perfis em caixas de marcar*

- **Pessoa que já tem conta (por exemplo, a do site)**: use o **mesmo e-mail** dela em **Novo usuário**. Em vez de erro, a tela avisa *Já existe uma conta com este e-mail* e pergunta se deve **Somar perfis a esta conta**. Confirmando, os perfis e as associações marcados passam a valer na conta que ela já tem: **não há senha nem link novo**, ela entra com a senha de sempre, escolhe o perfil ao entrar e recebe um e-mail de aviso. O sistema recusa conta que já é da equipe (edite o usuário na lista), conta desativada e conta que ainda não confirmou o e-mail. O Administrador de associação só consegue somar o perfil de Árbitro, nas associações dele.
- **Quem ficou com duas contas** (por exemplo `nome@gmail.com` e `nome+admin@gmail.com`): some os perfis da equipe à conta principal, como acima, e use **Desativar** na conta antiga. Nada é apagado e a auditoria continua com o nome de quem agiu.
- **Qual perfil vale em cada entrada**: cada sessão usa **um perfil por vez**, e a porta de entrada define quais servem.
  - **Site público**: sempre como Jogador. Quem é da equipe e entra no site sem esse perfil vê o botão **Ativar perfil de Jogador** e passa a ter os dois, sem perder nada.
  - **Gestão** (`/admin`): Administrador ou Administrador de associação. Com os dois, aparece **Entrar como…** depois da senha.
  - **Área de árbitros** (`/arbitros`): Administrador de associação, Árbitro ou Transmissão (com mais de um, aparece **Entrar como…**). O Administrador geral entra direto, sem escolha.
  - **Trocar perfil**: no menu da conta (canto superior), sem pedir a senha de novo, só entre os perfis da mesma porta de entrada. Como a sessão fica no navegador, trocar numa aba vale para as outras abas do mesmo navegador.
  - Quem é só Árbitro e tenta entrar pela Gestão recebe o aviso para usar `/arbitros/entrar`.
  - Se um perfil é retirado da conta, a sessão com aquele perfil cai na próxima renovação (até 30 minutos).
  - A conta da equipe não troca o e-mail pelo site (peça ao Administrador) e nunca é apagada pela limpeza das contas sem confirmar.
- **Último acesso**: a lista da equipe mostra, em cada pessoa, quando ela entrou pela última vez (atualiza a cada login ou renovação de sessão, no máximo a cada 5 minutos). Contas que ainda não entraram mostram "—".
- **Contas do site** (só o Administrador; aba ao lado de *Equipe* em **Usuários**): lista as contas criadas pelo público, com o e-mail escondido no meio (m***@dominio), se confirmou o e-mail, quando foi criada, quando saiu o último link, **último acesso**, se já tem ficha (cadastro) ligada e, para as que não confirmaram, o dia em que serão apagadas sozinhas (7 dias). O filtro *Só sem confirmar* e os contadores (sem confirmar, há mais de 1 dia, vencem em até 2 dias) mostram o que está parado; a etiqueta *domínio suspeito* indica e-mail com erro provável de digitação (ex.: gmial.com). Só nas contas sem confirmar há duas ações: **Reenviar link** (respeita o intervalo de 10 minutos) e **Corrigir e-mail** (troca o endereço digitado errado e manda o link só para o novo). Não é possível excluir contas nem mexer em senha ou nome por aqui.

  ![Contas criadas pelo público no site](manual/telas/24-contas-do-site.png)
*Contas criadas pelo público no site*

- **O público** cria a própria conta no site e só enxerga as próprias inscrições. Contas só do público (sem perfil de equipe) não entram na Gestão.
- **A pessoa altera os próprios dados** em **Minha conta > Dados pessoais** (site). Valem na hora, sem aprovação, e ficam na auditoria como "feita pela própria pessoa": telefone (e se é WhatsApp), apelido, RG, Instagram, endereço (com busca por CEP), tipo sanguíneo e contato de emergência. Tipo sanguíneo e emergência só a gestão vê.
- **Pedidos de correção** (menu da associação, botão **Pedidos de correção**): nome, data de nascimento e sexo definem a categoria, por isso a pessoa só **pede** (informando o motivo) e a diretoria da associação decide. A tela tem as abas *Em análise*, *Aprovados* e *Recusados*. Cada pedido mostra pessoa, CPF mascarado, de → para, motivo e o **impacto**: se a nova data ou o novo sexo tira a pessoa de uma categoria em que ela está inscrita, o sistema avisa em vermelho e pede confirmação ao aprovar; no caso do nome, avisa que ele muda também no histórico e nas súmulas. A inscrição **não é desfeita sozinha**: se for o caso, use **Desfazer aprovação** na ficha. **Recusar** exige o motivo, que a pessoa lê. A pessoa recebe e-mail com a decisão. O pedido não tem anexo de documento: se precisar, peça por e-mail. O CPF não entra aqui: só o Administrador corrige.

  ![Pedidos de correção de nome, nascimento e sexo](manual/telas/10-pedidos-de-correcao.png)
*Pedidos de correção de nome, nascimento e sexo*

- **Troca de e-mail da conta**: a própria pessoa faz em **Minha conta > Alterar e-mail**, informando o novo e-mail e a senha atual. O link vai para o e-mail **novo** (vale 1 hora) e o e-mail antigo recebe um aviso; só vale depois de abrir o link. O cadastro acompanha o e-mail novo no próximo acesso. Se alguém disser que não consegue entrar após a troca, é o e-mail novo que passa a valer.
- **Sessões e senha**: trocar a senha (pela pessoa, por recuperação ou pelo Administrador) ou o e-mail impede que as sessões abertas antes se renovem; elas caem em até 30 minutos (árbitro: até o fim do token). Trocar a senha pela própria conta mantém o perfil e a porta de entrada atuais. O aparelho que trocou a senha continua conectado.
- **Auditoria**: pedidos de correção (criação, aprovação, recusa), alterações feitas pela própria pessoa, correções de identificação, estornos, uniões de cadastro e exportações ficam registradas com quem fez e quando.

## 5B. Comunicação, períodos e diretoria

### Mailing (convites e comunicados)

Em **Associação > Mailing**, a associação envia convites e comunicados para a própria lista de e-mails pelo **Mailchimp da associação** (conta e chave dela, criptografada). A conexão é feita uma vez; depois é só criar campanhas.

![Mailing: conexão com o Mailchimp e campanhas](manual/telas/08-mailing.png)
*Mailing: conexão com o Mailchimp e campanhas*

1. **Conectar o Mailchimp**: nome e e-mail do remetente (o domínio precisa estar autenticado no Mailchimp) e a chave. A chave é digitada na tela e não é exibida de novo.
2. **Nova campanha**: escolha a lista de contatos (a diretoria declara que a lista tem base legal para receber convites; fica registrado quem declarou e quando), escreva o assunto e o texto (texto simples, parágrafos separados por linha em branco), o texto do botão e para onde ele leva. A prévia mostra o mesmo e-mail que será enviado.
3. **Teste e envio**: envie um teste para você primeiro (confira também o spam). Só então o disparo é liberado, e ele pede que você digite **ENVIAR**. O disparo é imediato e não pode ser desfeito.
4. **Resultados**: totais de entregues, aberturas (estimativa, porque alguns programas de e-mail bloqueiam a contagem), cliques e saídas, com o botão **Abriram** e **Não receberam**, e a exportação em CSV do que está na tela. Quem saiu da lista no Mailchimp nunca é reinscrito.
   - **Quem não recebeu** aparece como *Endereço não existe* (devolução definitiva), *Não entregue (temporário)* (caixa cheia, caixa inativa ou servidor fora do ar) ou *Recusado pelo Mailchimp* (qualquer outro caso). Para cada um, a tela mostra quantas devoluções o Mailchimp registrou, quando foi a última e se o Mailchimp já **parou de enviar** para aquele endereço (nesse caso, corrija o e-mail e reimporte como contato novo). Quem **clicou** aparece com o número de cliques, o último e o link; o filtro **Clicaram** lista só esses. Escolhendo o **período** ao lado da lista, a coluna **Depois do clique** cruza o e-mail de quem clicou com as fichas do período: *Associado no período*, *Solicitou · aguardando pagamento*, *Solicitou · em análise*, *Solicitou · recusada*, *Já era associado antes* (vínculo anterior ao clique, que não entra na conta da campanha) ou *Não solicitou*. O funil no alto resume enviados, abriram, clicaram, solicitaram e já associados. O cruzamento é só pelo **e-mail**: quem se inscreveu com outro e-mail não é encontrado. Cliques logo depois da abertura, ou em vários links de uma vez, podem ser verificação automática do provedor e vêm marcados.
   - O **motivo exato** da devolução (por exemplo, caixa cheia ou inativa) o Mailchimp não entrega ao sistema: ele aparece no relatório da campanha, em *Recipient activity*.

**Limites do plano grátis do Mailchimp:** 250 contatos, 500 e-mails por mês e 250 por dia. A tela mostra o resumo do plano, avisa ao chegar a 80% dos contatos e informa, antes do disparo, quantos dos 500 e-mails do mês aquele envio vai usar. Os avisos não bloqueiam; se o Mailchimp recusar por limite, a mensagem do erro é traduzida.

### Períodos e diretoria

Em **Associação > Períodos**, cada **período** é o ano da associação: tem datas (padrão 1º de janeiro a 31 de dezembro), **anuidade** (taxa de associação, paga uma vez por pessoa; vazio = sem anuidade) e as temporadas dos campeonatos realizados nele. Os períodos não se sobrepõem. O período é criado sozinho com a primeira temporada, ou em **+ Novo período**. Cada período tem os botões **Associados**, **Balanço** e **Editar**.

O **mandato** é a gestão eleita (duração livre): a **diretoria** é cadastrada dentro dele (**+ Novo mandato**) e os períodos de um mandato são seguidos, sem lacuna. Um período pode ser planejado antes da eleição e ficar com a gestão não definida.

![Períodos e mandatos da associação](manual/telas/09-periodos.png)
*Períodos e mandatos da associação*

### Painel "Hoje"

Ao entrar na associação, o painel **Hoje** (que também alimenta o número do **Início** no menu lateral, só com os pedidos de inscrição) resume o que precisa de você: pedidos de inscrição para analisar, comprovantes a conferir, correções de cadastro e parcelas atrasadas. Quando não há nada pendente, o painel diz isso.

## 5C. Página pública e textos legais

![Página pública da associação (quem somos, diretoria, contato)](manual/telas/05-pagina-publica.png)
*Página pública da associação (quem somos, diretoria, contato)*

![Textos legais: política de privacidade e termos, com versões](manual/telas/06-textos-legais.png)
*Textos legais: política de privacidade e termos, com versões*

## 6. Dados pessoais (LGPD)

Peça de cópia, correção ou eliminação de dados chega pelo e-mail de privacidade informado na política. Corrija o que for possível na ficha; a eliminação de um cadastro com histórico de jogos deve ser decidida pela diretoria. Mantenha os **Textos legais** atualizados: cada mudança é uma versão nova; marque "mudança relevante" quando alterar finalidades ou o uso de imagem. Mudança relevante sobe o número principal (2.0) e **todas as contas do site precisam aceitar de novo** no próximo acesso (aparece o resumo da mudança que você escreveu); mudança pequena (1.1) não pede nada.
