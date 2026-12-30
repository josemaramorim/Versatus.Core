import React, { useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  CircularProgress,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  Grid,
  InputLabel,
  MenuItem,
  Paper,
  Select,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TablePagination,
  TableRow,
  TextField,
  Typography,
} from '@mui/material';
import { DialogoResponsivo } from '../../../components/common/DialogoResponsivo';
import { Eraser, FileSearch, Search } from 'lucide-react';
import { useEnumOptions } from '../../../hooks/useEnums';
import { getApiHeaders } from '../../../config/api';
import { PAGAR_RECEBER } from '../FDocumento/types';
import { Lookup } from '../../../components/common/Lookup';
import { DocumentoConsulta } from '../FDocumento/DocumentoConsulta';
import { DocumentoCadastroConfig } from '../FDocumento/DocumentoCadastroConfig';
import { buscarEntidades } from '../FDocumento/buscas';
import { formatarData, formatarMoeda } from '../FDocumento/formatacao';
import { ENUM_PAI } from '../FDocumento/types';
import type { IDocumentoForm } from '../FDocumento/types';
import { MSG_SEM_RESULTADO, buscarParcelas, filtrosPadrao, infoParcela } from './consulta';
import type { IFiltrosParcela, IParcelaLinha } from './consulta';

// Pesquisa parcela doc. financeiro (rotina 413) — docs/spec_fconsultaparcelafinanceiro.md (E4-T09b).
// Só consulta: filtros → grade → Detalhar. Atr., Item fin. e Total ficam para o E11 (SelecaoDocumento).

const configDocumento = new DocumentoCadastroConfig();

const campoData = (label: string, valor: string, onChange: (v: string) => void) => (
  <TextField
    label={label}
    type="date"
    value={valor}
    variant="outlined"
    size="small"
    fullWidth
    onChange={(e) => onChange(e.target.value)}
    slotProps={{ inputLabel: { shrink: true } }}
  />
);

export const FConsultaParcelaFinanceiro: React.FC = () => {
  const [filtros, setFiltros] = useState<IFiltrosParcela>(filtrosPadrao());
  const [linhas, setLinhas] = useState<IParcelaLinha[] | null>(null);
  const [total, setTotal] = useState(0);
  const [pagina, setPagina] = useState(0);
  const [limite, setLimite] = useState(25);
  const [selecionada, setSelecionada] = useState<IParcelaLinha | null>(null);
  const [carregando, setCarregando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [documento, setDocumento] = useState<IDocumentoForm | null>(null);
  const acoes = useEnumOptions(ENUM_PAI.pagarReceber).options;
  const situacoes = useEnumOptions(ENUM_PAI.situacao).options;
  const rotuloSituacao = Object.fromEntries(situacoes.map((o) => [o.value, o.label]));

  const mudar = (parcial: Partial<IFiltrosParcela>) => setFiltros((f) => ({ ...f, ...parcial }));

  const pesquisar = async (novaPagina = 0, novoLimite = limite) => {
    setCarregando(true);
    setErro(null);
    setSelecionada(null);
    try {
      const r = await buscarParcelas(filtros, novaPagina + 1, novoLimite);
      setLinhas(r.items);
      setTotal(r.total);
      setPagina(novaPagina);
    } catch (e: any) {
      setErro(e.message);
    } finally {
      setCarregando(false);
    }
  };

  /** buttonCancelar → LimparControles. */
  const limpar = () => {
    setFiltros(filtrosPadrao());
    setLinhas(null);
    setTotal(0);
    setSelecionada(null);
    setErro(null);
  };

  /** Detalhar → FinanceiroUtil.ExecutarConsultaDoctoFinanceiro: o documento só para leitura (DÚVIDA-FC4). */
  const detalhar = async (linha: IParcelaLinha | null) => {
    if (!linha) return;
    setCarregando(true);
    try {
      const r = await fetch(configDocumento.getDetalheUrl(linha.idDocumento)!, { headers: getApiHeaders() });
      if (!r.ok) throw new Error('Não foi possível abrir o documento.');
      setDocumento(configDocumento.mapBackendToForm(await r.json()));
    } catch (e: any) {
      setErro(e.message);
    } finally {
      setCarregando(false);
    }
  };

  return (
    <Box sx={{ p: 3, display: 'flex', flexDirection: 'column', gap: 2 }}>
      <Typography variant="h5">Pesquisa parcela doc. financeiro</Typography>

      <Card variant="outlined">
        <CardContent>
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 3 }}>
              <FormControl fullWidth size="small" required>
                <InputLabel>Ação</InputLabel>
                <Select
                  label="Ação"
                  value={acoes.length ? filtros.pagarReceber : ''}
                  // Trocar a ação troca o tipo de entidade (UI-P02): a entidade escolhida não vale mais.
                  onChange={(e) => mudar({ pagarReceber: Number(e.target.value), idEntidade: null })}
                >
                  {acoes.map((o) => (
                    <MenuItem key={o.value} value={o.value}>
                      {o.label}
                    </MenuItem>
                  ))}
                </Select>
              </FormControl>
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>
              <FormControl fullWidth size="small">
                <InputLabel>Situação</InputLabel>
                <Select label="Situação" value={filtros.idSituacao} onChange={(e) => mudar({ idSituacao: Number(e.target.value) })}>
                  <MenuItem value={0}>Todos</MenuItem>
                  {situacoes.map((o) => (
                    <MenuItem key={o.value} value={o.value}>
                      {o.label}
                    </MenuItem>
                  ))}
                </Select>
              </FormControl>
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <Lookup tipo={filtros.pagarReceber === PAGAR_RECEBER.MovimentoCartao ? 'instituicaoFinanceira' : 'entidade'}
                key={filtros.pagarReceber}
                label="Entidade"
                endpoint={`entidade:${filtros.pagarReceber}`}
                buscar={buscarEntidades(filtros.pagarReceber)}
                value={filtros.idEntidade}
                onChange={(id) => mudar({ idEntidade: id })}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>{campoData('Vencimento de', filtros.vencimentoDe, (v) => mudar({ vencimentoDe: v }))}</Grid>
            <Grid size={{ xs: 12, sm: 3 }}>{campoData('Vencimento até', filtros.vencimentoAte, (v) => mudar({ vencimentoAte: v }))}</Grid>
            <Grid size={{ xs: 12, sm: 3 }}>{campoData('Emissão de', filtros.emissaoDe, (v) => mudar({ emissaoDe: v }))}</Grid>
            <Grid size={{ xs: 12, sm: 3 }}>{campoData('Emissão até', filtros.emissaoAte, (v) => mudar({ emissaoAte: v }))}</Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label="Número do documento"
                value={filtros.numeroDocumento}
                variant="outlined"
                size="small"
                fullWidth
                onChange={(e) => mudar({ numeroDocumento: e.target.value })}
                onKeyDown={(e) => e.key === 'Enter' && void pesquisar()}
              />
            </Grid>
          </Grid>
          <Stack direction="row" spacing={1} sx={{ mt: 2, justifyContent: 'flex-end' }}>
            <Button startIcon={<Eraser size={16} />} onClick={limpar} disabled={carregando}>
              Limpar
            </Button>
            <Button
              variant="outlined"
              startIcon={<FileSearch size={16} />}
              disabled={!selecionada || carregando}
              onClick={() => void detalhar(selecionada)}
            >
              Detalhar
            </Button>
            <Button
              variant="contained"
              startIcon={carregando ? <CircularProgress size={16} /> : <Search size={16} />}
              disabled={carregando}
              onClick={() => void pesquisar()}
            >
              Pesquisar
            </Button>
          </Stack>
        </CardContent>
      </Card>

      {erro && (
        <Alert severity="error" onClose={() => setErro(null)}>
          {erro}
        </Alert>
      )}
      {linhas && linhas.length === 0 && <Alert severity="info">{MSG_SEM_RESULTADO}</Alert>}

      {linhas && linhas.length > 0 && (
        <Paper variant="outlined">
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  {['Filial', 'Id – parc (documento)', 'Tipo', 'Situação', 'Vencimento', 'Valor', 'Pendente', 'Entidade', 'Complemento'].map(
                    (c) => (
                      <TableCell key={c} sx={{ fontWeight: 600 }}>
                        {c}
                      </TableCell>
                    ),
                  )}
                </TableRow>
              </TableHead>
              <TableBody>
                {linhas.map((l) => (
                  <TableRow
                    key={`${l.idFilial}-${l.idDocumentoParcela}`}
                    hover
                    selected={selecionada?.idDocumentoParcela === l.idDocumentoParcela}
                    onClick={() => setSelecionada(l)}
                    onDoubleClick={() => {
                      setSelecionada(l);
                      void detalhar(l);
                    }}
                    sx={{ cursor: 'pointer' }}
                  >
                    <TableCell>{l.idFilial}</TableCell>
                    <TableCell>{infoParcela(l)}</TableCell>
                    <TableCell>{l.siglaTipoDocumento}</TableCell>
                    <TableCell>{rotuloSituacao[l.idSituacao] ?? l.idSituacao}</TableCell>
                    <TableCell>{formatarData(l.dataVencimento)}</TableCell>
                    <TableCell align="right">{formatarMoeda(l.valor)}</TableCell>
                    <TableCell align="right">{formatarMoeda(l.valorPendente)}</TableCell>
                    <TableCell>{l.nomeEntidade ?? `#${l.idEntidade}`}</TableCell>
                    <TableCell>{l.complemento}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
          <TablePagination
            component="div"
            count={total}
            page={pagina}
            rowsPerPage={limite}
            rowsPerPageOptions={[10, 25, 50, 100]}
            labelRowsPerPage="Linhas por página"
            onPageChange={(_, p) => void pesquisar(p)}
            onRowsPerPageChange={(e) => {
              const novo = Number(e.target.value);
              setLimite(novo);
              void pesquisar(0, novo);
            }}
          />
        </Paper>
      )}

      <DialogoResponsivo open={documento !== null} onClose={() => setDocumento(null)} maxWidth="lg" fullWidth>
        <DialogTitle>Documento financeiro</DialogTitle>
        <DialogContent dividers>{documento && <DocumentoConsulta doc={documento} />}</DialogContent>
        <DialogActions>
          <Button onClick={() => setDocumento(null)}>Fechar</Button>
        </DialogActions>
      </DialogoResponsivo>
    </Box>
  );
};

export default FConsultaParcelaFinanceiro;
