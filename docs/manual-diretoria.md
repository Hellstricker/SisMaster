# Manual da diretoria

Do cadastro à classificação, na área de **Gestão** (`/admin`). Cada perfil vê só o que pode: o Administrador vê todas as associações; o Administrador de associação, só as dele.

## 1. Preparar a temporada

1. **Associação** > **Categorias**: cadastre as categorias (nome, idade mínima, sexo, se aceita atleta abaixo da idade mínima, mínimo de períodos em quadra e fora para o rodízio).
2. **Associação** > **Locais**: os ginásios onde os jogos acontecem.
3. **Associação** > **Página pública** e **Textos legais**: o que aparece no site (quem somos, diretoria, contato) e os dados da controladora para a política de privacidade. Preencha o CNPJ, o endereço, o encarregado de dados e o foro.
4. Crie o **campeonato** e a **temporada** (ano e datas das inscrições). Na temporada, escolha as categorias, defina a **taxa de inscrição** e o **valor de cada categoria** (e descontos por combinação, se houver). Veja a seção *Taxa e descontos* abaixo.
5. **Associação** > (a associação) > **Pagamento**: cadastre a **chave Pix** (tipo da chave, chave e favorecido). Ela entra nas mensagens de aprovação e de cobrança. Sem chave, a mensagem sai sem a parte do Pix.
6. Abra as inscrições (chave "Inscrições habilitadas"). Elas aparecem no site público dentro das datas.

### Taxa e descontos

Na tela **Inscrições** da temporada, a faixa colorida no alto ("Inscrições habilitadas/desabilitadas") traz os botões **Taxa e descontos**, **Valores das categorias**, **Gerar cobranças** e **Habilitar/Desabilitar inscrições**. Com a temporada encerrada, os dois primeiros ficam desabilitados.

**Taxa e descontos** reúne a taxa de inscrição e os três tipos de desconto:

- **Por combinação de categorias**: percentual ou valor, para quem se inscreve em certas categorias juntas.
- **Por indicação**: percentual, só existe se a temporada tiver percentual de indicação maior que zero. Vincule quem indicou em **Ações > Indicação**.
- **Individual**: cadastre os **tipos** (por exemplo, ABABAS CAMP, 25% com teto de R$ 200,00) na seção *Tipos de desconto individual*. Cada tipo é percentual (com teto opcional) ou valor fixo. O desconto individual incide sobre o total das categorias já com o desconto por combinação. Mudar ou apagar um tipo não altera descontos já dados.

Os descontos somam, sem passar do total. Para dar um desconto a uma pessoa, use **Ações > Financeiro > Descontos…** na ficha: escolha um tipo cadastrado ou informe um valor livre, com observação. Se a ficha já tem cobrança, ela é recalculada na hora; o sistema recusa se a pessoa já pagou mais que o novo valor final.

## 2. Inscrições

Cada pessoa se inscreve pelo site (ou a diretoria cadastra em **+ Nova inscrição**, ou importa uma planilha). Na tela **Inscrições** da temporada:

- **Aprovar ou recusar por categoria.** Se a idade ou o sexo fogem do esperado, o sistema avisa e pede uma justificativa para aprovar mesmo assim. A recusa exige o motivo, que a pessoa vê no site; quem se inscreveu pelo site recebe e-mail a cada aprovação, recusa e pagamento confirmado. Nas fichas feitas pela diretoria o aviso é opcional: marque **Avisar a pessoa por e-mail** na janela (o e-mail do cadastro pode estar desatualizado).
- **Registrar a taxa.** Com a taxa paga, os pedidos aprovados viram *Efetivada* e a pessoa é **Associada naquela temporada**: a associação vale por temporada, então a lista mostra "Associado na temporada" ou "Não associado na temporada", e a pessoa vê isso em Minha conta > Associação. Estorne um pagamento errado em **Ações > Ver / estornar pagamentos** (com motivo; o lançamento fica no histórico).
- **Só associação.** Em **+ Nova inscrição** (e no site, "Quero apenas me associar") dá para registrar quem quer ser associado sem jogar: não tem categoria nem dados de atleta, passa por aprovação e taxa e termina aí, sem equipe e sem cobrança final. Para que a pessoa passe a jogar, use **Ações > Incluir em categoria…** (só a diretoria; a taxa já paga é aproveitada).
- **Apelido** (opcional): aparece na lista no formato Nome “Apelido” e entra na busca. Não vai para súmula, placar nem páginas públicas.
- **Corrigir dados** da ficha (altura, peso, posição, apelido, plano, e-mail, telefone) em **Ações**. Nome, CPF, nascimento e sexo só o Administrador corrige, em **Corrigir identificação** (fica na auditoria).
- **Desfazer aprovação** e **Reabrir pedido recusado** ficam em **Ações**. Quem já está em equipe precisa sair dela antes.
- **Cadastro duplicado?** O Administrador usa **Ações > Unir cadastro duplicado**, informando o CPF do duplicado: as fichas e a conta do site passam para o cadastro principal e o duplicado é apagado. Não desfaz; fica na auditoria.
- **Conta criada com outro e-mail?** O Administrador usa **Ações > Autorizar ligação com conta do site**, informando o e-mail da conta. Quando a pessoa entrar nessa conta (e-mail confirmado) e digitar o CPF certo, o cadastro é ligado a ela, sem mudar nenhum dado. A autorização some depois de usada e pode ser cancelada (e-mail em branco).
- A coluna da pessoa mostra se a inscrição veio do **Site** (com o protocolo, por exemplo 2027-0142) ou da **Diretoria**, e se a conta do site está ligada.
- **Exportar** gera a lista em planilha (CPF e contato só saem se você marcar; cada exportação fica registrada).
- **Avisar a pessoa sobre o pagamento.** O menu **Ações** da ficha é dividido em *Cadastro*, *Campeonato*, *Financeiro*, *Avisar* e *Pedidos*. Em **Financeiro > Link de pagamento…** informe o link individual da ficha (plataforma externa, só https://); também dá para colocá-lo na janela de aprovação. Em **Avisar**:
  - **Avisar por WhatsApp…** abre o WhatsApp com a mensagem pronta (aprovação, lembrete de taxa, cobrança ou recusa) para você enviar; exige telefone na ficha. O envio é manual, feito por você, e fica registrado na auditoria.
  - **Enviar aviso por e-mail…** reenvia a mesma mensagem por e-mail.

  A mensagem é a mesma nos dois canais: valor, chave Pix da associação e o link da ficha, se houver. O aviso não dá baixa: o pagamento continua sendo registrado por você.
- Depois de encerrar as inscrições, **Gerar cobranças** calcula o total por pessoa (categorias menos descontos) e o saldo em aberto; registre os pagamentos do saldo na ficha.

### Financeiro da temporada

Na temporada, **Financeiro da temporada** mostra o dinheiro em um só lugar:

- **Resumo:** recebido, a receber, cobrança final prevista e quem está em atraso.
- **Fichas:** devido, pago e saldo de cada pessoa, com filtros (em aberto, quitadas) e busca por nome, apelido ou CPF. A ficha traz o botão **Parcelas** quando há plano.
- **Extrato:** cada lançamento com quem registrou e quando. O estorno aparece em vermelho, com o motivo, e nunca apaga o lançamento nem o comprovante.
- **Por equipe** (só em torneio aberto): a diretoria registra de uma vez a taxa de vários atletas da equipe, com **um comprovante só**. Cada atleta continua com a própria taxa e entra no elenco quando ela é registrada; o pagamento da equipe é só um jeito de lançar várias taxas juntas.

**Plano de parcelas.** Na temporada, defina o mês da 1ª parcela, o número de parcelas e o dia do vencimento. A taxa de inscrição é paga à vista; o que sobra do valor final é dividido em parcelas mensais. Cada pagamento do saldo quita as parcelas mais antigas em aberto (pagar adiantado quita as seguintes). A ABABAS não cobra multa nem juros. Em **Regras de atraso** dá para ligar o **aviso nos jogos**: quando um atleta com parcela vencida há mais de N dias é relacionado, a diretoria vê um aviso. O aviso é só para a diretoria e **nunca impede de jogar**.

**Comprovante de pagamento.** Ao registrar a taxa ou o saldo, anexe o comprovante (JPG, PNG ou PDF, até 5 MB; só a diretoria vê). Se o mesmo arquivo já foi usado em outro pagamento, o sistema avisa e só registra com um **motivo** (fica na auditoria), por exemplo um Pix que cobre duas pessoas.

**Comprovante enviado pela pessoa.** Em **Minha conta > Parcelas** no site, a pessoa vê as parcelas e envia o comprovante de um pagamento. Ele **não dá baixa**: aparece na ficha como **📎 a conferir**. Para registrar, abra o pagamento da ficha e escolha o arquivo em *Enviado pela pessoa pelo site, a conferir*. Depois disso o site mostra "Pagamento registrado".

### Pagamento online por link (cartão ou Pix)

Convive com o Pix e o comprovante. Fica **desligado** até a associação ligar em **Pagamento da associação › Pagamento online** (só liga se o ambiente tem a Rede configurada).

- **Configurar**: formas (cartão/Pix), máximo de parcelas, validade padrão do link (1 a 15 dias), se a própria pessoa pode gerar no site e se a baixa é automática.
- **Gerar na ficha**: ⋯ › **Cobrança online (cartão/Pix)…**; escolha taxa ou saldo, parcelas e validade, e copie o link para enviar. Dá para consultar o pagamento na hora ou cancelar o link.
- **Taxa de inscrição**: o link vai no e-mail de aprovação. Em **Taxa e descontos** há a **data limite para pagar a taxa**: o link nunca passa dela e, depois dela, não sai link novo (você ainda registra o pagamento à mão).
- **Baixa**: paga pelo link, o sistema lança o pagamento sozinho (se a baixa automática estiver ligada) e o extrato mostra a origem. Se algo não couber (taxa já paga, por exemplo), o link mostra um aviso em vermelho para você conferir.
- A pessoa paga na página da operadora; os dados do cartão nunca passam pelo sistema.

## 2B. Torneio aberto e equipes inscritas

Na temporada, o campo **Público do campeonato** pode ser **Aberto (qualquer pessoa)**: participar **não cria vínculo de associado** (a pessoa aparece como *Participante*). Em campeonato aberto, o site pergunta se a pessoa é **responsável por uma equipe** ou quer jogar **sem equipe** (inscrição individual, como sempre).

Fluxo da equipe, na tela **Equipes inscritas** (cartão na temporada):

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

A mesa opera o jogo pelo celular (veja o *Manual da mesa*). A diretoria:

- **Importa a súmula do FIBA LiveStats** (Tela de importação, por código do jogo), quando for o caso. A conferência bloqueia a importação se algo não bate.
- **Reabre uma súmula encerrada** por engano, com motivo.
- **Classificação**: atualiza sozinha ao encerrar cada jogo e avança as fases. O site público mostra jogos, resultados e classificação.

## 5. Contas e acessos

- **Usuários**: o Administrador cria as contas da equipe (Administrador de associação, Árbitro/mesário) e define os acessos. A pessoa recebe uma senha temporária e troca no primeiro acesso.
- **O público** cria a própria conta no site e só enxerga as próprias inscrições. Contas do público não entram na Gestão.
- **Auditoria**: correções de identificação, estornos, uniões de cadastro e exportações ficam registradas com quem fez e quando.

## 6. Dados pessoais (LGPD)

Peça de cópia, correção ou eliminação de dados chega pelo e-mail de privacidade informado na política. Corrija o que for possível na ficha; a eliminação de um cadastro com histórico de jogos deve ser decidida pela diretoria. Mantenha os **Textos legais** atualizados: cada mudança é uma versão nova; marque "mudança relevante" quando alterar finalidades ou o uso de imagem. Mudança relevante sobe o número principal (2.0) e **todas as contas do site precisam aceitar de novo** no próximo acesso (aparece o resumo da mudança que você escreveu); mudança pequena (1.1) não pede nada.
