import type { ReactNode } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider, useAuth, RequerAdministrador, RequerGestao, RequerLogin } from './auth/AuthContext';
import Login from './pages/Acesso/Login';
import MinhaConta from './pages/Acesso/MinhaConta';
import Usuarios from './pages/Acesso/Usuarios';
import RedefinirSenha from './pages/Acesso/RedefinirSenha';
import { ThemeContext } from './contexts/ThemeContext';
import { useTheme } from './hooks/useTheme';
import AppLayout from './components/Layout/AppLayout';
import ListaAssociacoes from './pages/Associacoes/ListaAssociacoes';
import DetalheAssociacao from './pages/Associacoes/DetalheAssociacao';
import DetalheCampeonato from './pages/Campeonatos/DetalheCampeonato';
import DetalheTemporada from './pages/Temporadas/DetalheTemporada';
import CategoriasAssociacao from './pages/Categorias/CategoriasAssociacao';
import InscricoesTemporada from './pages/Inscricoes/InscricoesTemporada';
import FinanceiroTemporada from './pages/Financeiro/FinanceiroTemporada';
import EquipesTemporada from './pages/Equipes/EquipesTemporada';
import EquipesInscritas from './pages/Inscricoes/EquipesInscritas';
import FasesTemporada from './pages/Fases/FasesTemporada';
import DetalheFase from './pages/Fases/DetalheFase';
import LocaisAssociacao from './pages/Locais/LocaisAssociacao';
import PaginaPublica from './pages/Associacoes/PaginaPublica';
import NoticiasAssociacao from './pages/Associacoes/NoticiasAssociacao';
import EditarNoticia from './pages/Associacoes/EditarNoticia';
import MailingAssociacao from './pages/Associacoes/MailingAssociacao';
import TextosLegais from './pages/Associacoes/TextosLegais';
import PagamentoDaAssociacao from './pages/Associacoes/PagamentoDaAssociacao';
import PeriodosDaAssociacao from './pages/Associacoes/PeriodosDaAssociacao';
import PedidosDeCorrecao from './pages/Associacoes/PedidosDeCorrecao';
import ContasDoSite from './pages/Acesso/ContasDoSite';
import VisaoGeralDaCobranca from './pages/Cobranca/VisaoGeralDaCobranca';
import Logs from './pages/Logs/Logs';
import AcessosAoSite from './pages/Acessos/AcessosAoSite';
import CustosDoSistema from './pages/Cobranca/CustosDoSistema';
import CobrancaDoPeriodo from './pages/Cobranca/CobrancaDoPeriodo';
import AssociadosDoPeriodo from './pages/Associacoes/AssociadosDoPeriodo';
import DiretoriaDoMandato from './pages/Associacoes/DiretoriaDoMandato';
import BalancoDoPeriodo from './pages/Associacoes/BalancoDoPeriodo';
import ClassificacaoFase from './pages/Fases/ClassificacaoFase';
import JogosTemporada from './pages/Jogos/JogosTemporada';
import DetalheJogo from './pages/Jogos/DetalheJogo';
import PrepararSumula from './pages/Sumula/PrepararSumula';
import ImportarFiba from './pages/Sumula/ImportarFiba';
import JogosDoDia from './pages/Arbitros/JogosDoDia';
import Transmissao from './pages/Arbitros/Transmissao';
import { AREA_ARBITROS } from './utils/area';
import { DialogoProvider } from './components/Dialogo/Dialogo';
import JanelasAcessiveis from './components/Dialogo/JanelasAcessiveis';

/** Perfil Transmissão vê só a lista de jogos com o link da faixa; os demais, os jogos do dia da mesa. */
function InicioDaArbitragem() {
  const { usuario } = useAuth();
  return usuario?.perfil === 'Transmissao' ? <Transmissao /> : <JogosDoDia />;
}

function SomenteArbitragem({ children }: { children: ReactNode }) {
  const { usuario } = useAuth();
  return usuario?.perfil === 'Transmissao' ? <Navigate to="/" replace /> : <>{children}</>;
}

export default function App() {
  const { theme, toggle } = useTheme();

  return (
    <ThemeContext.Provider value={{ theme, toggle }}>
      <BrowserRouter basename={AREA_ARBITROS ? '/arbitros' : '/admin'}>
        <AuthProvider>
          <DialogoProvider>
          <JanelasAcessiveis />
          {AREA_ARBITROS ? (
            // Área do árbitro: só os jogos agendados e a súmula (nada de inscrições, financeiro ou cadastros).
            <Routes>
              <Route path="/entrar" element={<Login />} />
              <Route path="/redefinir-senha" element={<RedefinirSenha />} />
              <Route element={<RequerLogin />}>
                <Route element={<AppLayout />}>
                  <Route path="/minha-conta" element={<MinhaConta />} />
                  <Route path="/" element={<InicioDaArbitragem />} />
                  <Route path="/jogos/:id/sumula" element={<SomenteArbitragem><PrepararSumula /></SomenteArbitragem>} />
                  <Route path="*" element={<InicioDaArbitragem />} />
                </Route>
              </Route>
            </Routes>
          ) : (
            <Routes>
              <Route path="/entrar" element={<Login />} />
              <Route path="/redefinir-senha" element={<RedefinirSenha />} />
              <Route element={<RequerLogin />}>
                <Route element={<AppLayout />}>
                  <Route path="/minha-conta" element={<MinhaConta />} />
                  <Route element={<RequerGestao />}>
                    <Route path="/" element={<ListaAssociacoes />} />
                    <Route path="/associacoes" element={<ListaAssociacoes />} />
                    <Route path="/usuarios" element={<Usuarios />} />
                    <Route path="/logs" element={<Logs />} />
                    <Route element={<RequerAdministrador />}>
                      <Route path="/usuarios/contas-do-site" element={<ContasDoSite />} />
                      <Route path="/acessos-ao-site" element={<AcessosAoSite />} />
                      <Route path="/cobranca-sistema" element={<VisaoGeralDaCobranca />} />
                      <Route path="/cobranca-sistema/custos" element={<CustosDoSistema />} />
                      <Route path="/cobranca-sistema/periodos/:periodoId" element={<CobrancaDoPeriodo />} />
                    </Route>
                    <Route path="/associacoes/:id" element={<DetalheAssociacao />} />
                    <Route path="/associacoes/:id/categorias" element={<CategoriasAssociacao />} />
                    <Route path="/associacoes/:id/locais" element={<LocaisAssociacao />} />
                    <Route path="/associacoes/:id/pagina-publica" element={<PaginaPublica />} />
                    <Route path="/associacoes/:id/noticias" element={<NoticiasAssociacao />} />
                    <Route path="/associacoes/:id/mailing" element={<MailingAssociacao />} />
                    <Route path="/associacoes/:id/noticias/:noticiaId" element={<EditarNoticia />} />
                    <Route path="/associacoes/:id/textos-legais" element={<TextosLegais />} />
                    <Route path="/associacoes/:id/pagamento" element={<PagamentoDaAssociacao />} />
                    <Route path="/associacoes/:id/periodos" element={<PeriodosDaAssociacao />} />
                    <Route path="/associacoes/:id/pedidos-de-correcao" element={<PedidosDeCorrecao />} />
                    <Route path="/associacoes/:id/periodos/:periodoId/associados" element={<AssociadosDoPeriodo />} />
                    <Route path="/associacoes/:id/mandatos/:mandatoId/diretoria" element={<DiretoriaDoMandato />} />
                    <Route path="/associacoes/:id/periodos/:periodoId/balanco" element={<BalancoDoPeriodo />} />
                    <Route path="/campeonatos/:id" element={<DetalheCampeonato />} />
                    <Route path="/temporadas/:id" element={<DetalheTemporada />} />
                    <Route path="/temporadas/:id/inscricoes" element={<InscricoesTemporada />} />
                    <Route path="/temporadas/:id/financeiro" element={<FinanceiroTemporada />} />
                    <Route path="/temporadas/:id/equipes" element={<EquipesTemporada />} />
                    <Route path="/temporadas/:id/equipes-inscritas" element={<EquipesInscritas />} />
                    <Route path="/temporadas/:id/fases" element={<FasesTemporada />} />
                    <Route path="/fases/:id" element={<DetalheFase />} />
                    <Route path="/fases/:id/classificacao" element={<ClassificacaoFase />} />
                    <Route path="/temporadas/:id/jogos" element={<JogosTemporada />} />
                    <Route path="/jogos/:id" element={<DetalheJogo />} />
                    <Route path="/jogos/:id/sumula" element={<PrepararSumula />} />
                    <Route path="/jogos/:id/sumula/importar-fiba" element={<ImportarFiba />} />
                  </Route>
                </Route>
              </Route>
            </Routes>
          )}
          </DialogoProvider>
        </AuthProvider>
      </BrowserRouter>
    </ThemeContext.Provider>
  );
}
