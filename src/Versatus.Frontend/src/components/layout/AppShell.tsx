import React, { useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { Box } from '@mui/material';
import { TopBar } from './TopBar';
import { TabBar } from './TabBar';
import { ContextualSidebar } from './ContextualSidebar';
import { useTabs, TabScopeContext } from '../../context/TabsContext';
import { useMenu } from '../../context/MenuContext';
import { montarCaminhoRotina } from '../../hooks/caminhoRotina';

// Importações de todas as páginas — keep-alive: ficam montadas, apenas ocultas por CSS
import { FEntidade } from '../../pages/AcessoGlobal/FEntidade';
import { FParametro } from '../../pages/AcessoGlobal/FParametro';
import { FCondicaoPagamento } from '../../pages/AcessoGlobal/FCondicaoPagamento';
import { FHistoricoPadrao } from '../../pages/AcessoGlobal/FHistoricoPadrao';
import { FClienteSpc } from '../../pages/AcessoGlobal/FClienteSpc';
import { FTipoDocumento } from '../../pages/AcessoGlobal/FTipoDocumento';
import { FIndiceEconomico } from '../../pages/AcessoGlobal/FIndiceEconomico';
import { FTipoComissao } from '../../pages/AcessoGlobal/FTipoComissao';
import { FPais } from '../../pages/AcessoGlobal/FPais';
import { FEstado } from '../../pages/AcessoGlobal/FEstado';
import { FTipoLogradouro } from '../../pages/AcessoGlobal/FTipoLogradouro';
import { FCidade } from '../../pages/AcessoGlobal/FCidade';
import { FBairro } from '../../pages/AcessoGlobal/FBairro';
import { FTipoContato } from '../../pages/AcessoGlobal/FTipoContato';
import { FCategoria } from '../../pages/AcessoGlobal/FCategoria';
import { FClienteConceito } from '../../pages/AcessoGlobal/FClienteConceito';
import { FTipoBem } from '../../pages/AcessoGlobal/FTipoBem';
import { FMeioPublicidade } from '../../pages/AcessoGlobal/FMeioPublicidade';
import { FAreaVenda } from '../../pages/AcessoGlobal/FAreaVenda';
import { FRota } from '../../pages/AcessoGlobal/FRota';
import { FPortador } from '../../pages/AcessoGlobal/FPortador';
import { FCnae } from '../../pages/AcessoGlobal/FCnae';
import { FTipoEspecificoEntidade } from '../../pages/AcessoGlobal/FTipoEspecificoEntidade';
import { FNaturezaJuridica } from '../../pages/AcessoGlobal/FNaturezaJuridica';
import { FGrauInstrucao } from '../../pages/AcessoGlobal/FGrauInstrucao';
import { FCaixaBanco } from '../../pages/Financeiro/FCaixaBanco';
import { FDocumento } from '../../pages/Financeiro/FDocumento';
import { FConsultaParcelaFinanceiro } from '../../pages/Financeiro/FConsultaParcelaFinanceiro';
import { FMovimentoCaixaBanco } from '../../pages/Financeiro/FMovimentoCaixaBanco';
import { DashboardScreen } from './DashboardScreen';

/** Mapa de rota → componente correspondente */
const PAGINA_MAP: Record<string, React.ComponentType> = {
  '/acesso-global/entidade': FEntidade,
  '/acesso-global/parametro': FParametro,
  '/acesso-global/condicao-pagamento': FCondicaoPagamento,
  // Rotina 27 (GLOROTINA, RotaWeb NULL, módulo Acesso Global) → '/acesso-global/historicopadrao' (E5-T09b0a).
  '/acesso-global/historicopadrao': FHistoricoPadrao,
  // Rotina 162 (GLOROTINA, objeto FClienteSpc) → '/acesso-global/clientespc' (spec_entidade_cliente_parte4).
  '/acesso-global/clientespc': FClienteSpc,
  // Rotina 5 (GLOROTINA, RotaWeb NULL, módulo Acesso Global) → '/acesso-global/tipodocumento' (E5-T09b0b).
  '/acesso-global/tipodocumento': FTipoDocumento,
  // Rotina 36 (GLOROTINA, módulo Acesso Global) → '/acesso-global/indiceeconomico' (E5-T09b0c0).
  '/acesso-global/indiceeconomico': FIndiceEconomico,
  // Rotina 97 (GLOROTINA, módulo Acesso Global) → '/acesso-global/tipocomissao' (spec_ftipocomissao TC-D1).
  '/acesso-global/tipocomissao': FTipoComissao,
  // Cadastro em grade (spec_cadastro_dinamico, PX-20a): rotinas 48 (FPais), 15 (FEstado) e 19 (CadastroDinamico
  // ITipoLogradouro → MenuService.FormatRota).
  '/acesso-global/pais': FPais,
  '/acesso-global/estado': FEstado,
  '/acesso-global/itipologradouro': FTipoLogradouro,
  // PX-20b (spec_cadastro_cidade_bairro): rotinas 12 (FCidade) e 8 (FBairro), no cadastro em grade.
  '/acesso-global/cidade': FCidade,
  '/acesso-global/bairro': FBairro,
  // PX-21 (spec_cadastro_tipo_contato): rotina 80 (CadastroDinamico ITipoContato → MenuService.FormatRota).
  '/acesso-global/itipocontato': FTipoContato,
  // PX-31 (spec_cadastro_categoria): rotina 9 (FCategoria), no cadastro em grade.
  '/acesso-global/categoria': FCategoria,
  // Cadastros do papel Cliente (spec_cadastros_cliente_grade): rotinas 40, 161, 41, 7, 38 e 39 (MenuService.FormatRota).
  '/acesso-global/clienteconceito': FClienteConceito,
  '/acesso-global/itipobem': FTipoBem,
  '/acesso-global/imeiopublicidade': FMeioPublicidade,
  '/acesso-global/iareavenda': FAreaVenda,
  '/acesso-global/irota': FRota,
  '/acesso-global/iportador': FPortador,
  // PX-22 (spec_cadastro_cnae): rotina 14 (FCnae), no cadastro em grade.
  '/acesso-global/cnae': FCnae,
  // PX-23 (spec_cadastro_tipo_especifico): rotina 417 (FTipoEspecificoEntidade), no cadastro em grade (E5, E6).
  '/acesso-global/tipoespecificoentidade': FTipoEspecificoEntidade,
  // PX-24/25 (spec_cadastro_natureza_grau): rotina 16 (natureza jurídica, E7) e rotina 142 (grau de instrução, E8).
  '/acesso-global/naturezajuridica': FNaturezaJuridica,
  '/acesso-global/igrauinstrucao': FGrauInstrucao,
  // Rotina 29 (GLOROTINA, RotaWeb NULL) → prefixo do módulo + 'caixabanco' (MenuService.FormatRota).
  '/financeiro/caixabanco': FCaixaBanco,
  // Rotina 44 (GLOROTINA, RotaWeb NULL) → '/financeiro/documento'. As rotinas 325/326 não têm tela própria (DÚVIDA-FD2).
  '/financeiro/documento': FDocumento,
  // Rotina 413 (GLOROTINA, RotaWeb NULL) → '/financeiro/consultaparcelafinanceiro' (E4-T09b).
  '/financeiro/consultaparcelafinanceiro': FConsultaParcelaFinanceiro,
  // Rotina 30 (GLOROTINA, RotaWeb NULL) → '/financeiro/movimentocaixabanco' (E5-T09a).
  '/financeiro/movimentocaixabanco': FMovimentoCaixaBanco,
};

/** Título reserva da aba — só quando a rota não está no menu (R8/R10 da spec de breadcrumb). */
const ROTA_TITULO_MAP: Record<string, string> = {
  '/acesso-global/entidade': 'Cadastro Entidade',
  '/acesso-global/parametro': 'Parâmetros',
  '/acesso-global/condicao-pagamento': 'Condições de Pagamento',
  '/acesso-global/historicopadrao': 'Histórico padrão',
  '/acesso-global/tipodocumento': 'Tipo de documento',
  '/acesso-global/indiceeconomico': 'Índice econômico',
  '/acesso-global/tipocomissao': 'Tipo comissão',
  '/financeiro/caixabanco': 'Caixa / Banco',
  '/financeiro/documento': 'Documento financeiro',
  '/financeiro/consultaparcelafinanceiro': 'Pesquisa parcela doc. financeiro',
  '/financeiro/movimentocaixabanco': 'Movimento de caixa/conta',
};

/** Componente memoizado para congelar renderizações de abas inativas */
const TabKeepAliveWrapper = React.memo<{
  isAtiva: boolean;
  children: React.ReactNode;
}>(
  ({ isAtiva, children }) => (
    <Box
      sx={{
        display: isAtiva ? 'block' : 'none',
        height: '100%',
      }}
    >
      {children}
    </Box>
  ),
  (prevProps, nextProps) => prevProps.isAtiva === nextProps.isAtiva
);

export const AppShell: React.FC = () => {
  const { abas, abaAtivaId, abrirAba } = useTabs();
  const { modulos, isLoading: carregandoMenu } = useMenu();
  const location = useLocation();
  const initializedRef = useRef(false);
  const lastPathRef = useRef<string | null>(null);
  // FR-01/02: menu temporário (abaixo de md), aberto pelo ☰ da barra de cima.
  const [menuMovelAberto, setMenuMovelAberto] = useState(false);

  // Sincronização da URL inicial / mudança de URL no navegador
  useEffect(() => {
    const currentPath = location.pathname;
    if (!PAGINA_MAP[currentPath]) {
      lastPathRef.current = currentPath;
      return;
    }
    // R10 — título = nome da rotina no menu (igual a abrir pela barra lateral); aguarda o menu carregar.
    if (carregandoMenu) return;
    const titulo = montarCaminhoRotina(modulos, currentPath)?.rotina ?? ROTA_TITULO_MAP[currentPath] ?? currentPath;

    const jaExisteAbaParaPath = abas.some(a => a.rota === currentPath);
    const pathMudou = lastPathRef.current !== null && lastPathRef.current !== currentPath;
    if (!initializedRef.current || (pathMudou && !jaExisteAbaParaPath)) {
      initializedRef.current = true;
      abrirAba({ titulo, rota: currentPath });
    }
    lastPathRef.current = currentPath;
  }, [location.pathname, abrirAba, carregandoMenu, modulos]);

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', minHeight: '100vh', bgcolor: 'background.default' }}>
      {/* Barra superior fixa */}
      <TopBar onAbrirMenu={() => setMenuMovelAberto(true)} />

      <Box sx={{ display: 'flex', flexGrow: 1, position: 'relative', overflow: 'hidden' }}>
        {/* Sidebar de navegação */}
        <ContextualSidebar abertoMovel={menuMovelAberto} onFecharMovel={() => setMenuMovelAberto(false)} />

        {/* Coluna Direita: Barra de Abas + Conteúdo Principal */}
        <Box sx={{ display: 'flex', flexDirection: 'column', flexGrow: 1, minWidth: 0, overflow: 'hidden' }}>
          {/* Barra de abas — posicionada à direita da Sidebar */}
          <TabBar />

          {/* Área de conteúdo principal */}
          <Box
            component="main"
            sx={{
              flexGrow: 1,
              minWidth: 0,
              overflowX: 'auto',
              bgcolor: 'background.default',
              position: 'relative',
            }}
          >
            {/* Início (dashboard): sem abas abertas ou quando o usuário escolhe "Início" (R4) */}
            {(abas.length === 0 || abaAtivaId === null) && <DashboardScreen />}

            {/* Keep-Alive Memoizado: cada aba fica montada em memória e isolada com seu próprio ID no TabScopeContext */}
            {abas.map(aba => {
              const Pagina = PAGINA_MAP[aba.rota];
              if (!Pagina) return null;
              return (
                <TabKeepAliveWrapper key={aba.id} isAtiva={aba.id === abaAtivaId}>
                  <TabScopeContext.Provider value={aba.id}>
                    <Pagina />
                  </TabScopeContext.Provider>
                </TabKeepAliveWrapper>
              );
            })}
          </Box>
        </Box>
      </Box>
    </Box>
  );
};
