import React, { useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Checkbox,
  FormControlLabel,
  Grid,
  MenuItem,
  Paper,
  Snackbar,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material';
import { Lookup } from '../../../components/common/Lookup';
import { useEnumOptions } from '../../../hooks/useEnums';
import {
  GRUPO_MEIO_SPC,
  GRUPO_TIPO_SPC,
  MSG_HISTORICO_VAZIO,
  aplicarTipo,
  buscarDados,
  buscarSugestao,
  camposVisiveis,
  dataCurta,
  gravar,
  lancamentoVazio,
  validarIr,
  validarLancamento,
  type IDadosSpc,
  type ILancamentoSpc,
} from './clienteSpc';

// Tela Cliente SPC — docs/spec_entidade_cliente_parte4.md v1.0 (CL4-D1). Rotina 162 (GLOROTINA, objeto FClienteSpc) →
// '/acesso-global/clientespc' (MenuService.FormatRota). Padrão C: cliente + Ir, histórico e o lançamento novo.

export const FClienteSpc: React.FC = () => {
  const tipos = useEnumOptions(GRUPO_TIPO_SPC).options;
  const meios = useEnumOptions(GRUPO_MEIO_SPC).options;
  const [idCliente, setIdCliente] = useState<number | null>(null);
  const [dados, setDados] = useState<IDadosSpc | null>(null);
  const [lanc, setLanc] = useState<ILancamentoSpc | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  /** OP-SPC-07 (LimparTela). */
  const limpar = () => {
    setIdCliente(null);
    setDados(null);
    setLanc(null);
    setErro(null);
  };

  /** OP-SPC-07 (Filtrar + SetBinder). */
  const ir = async () => {
    const msg = validarIr(idCliente);
    if (msg) return setErro(msg);
    setOcupado(true);
    try {
      const [d, s] = await Promise.all([buscarDados(idCliente!), buscarSugestao(idCliente!, null)]);
      if (!d || !s) return setErro('O cliente informado não está cadastrado.');
      setDados(d);
      setLanc({ ...lancamentoVazio(s.data), meioSpc: s.meioSpc });
      setErro(null);
    } finally {
      setOcupado(false);
    }
  };

  /** OP-SPC-02: o servidor sugere o conceito da Baixa. */
  const trocarTipo = async (tipo: number | null) => {
    if (!lanc || !idCliente) return;
    const s = tipo ? await buscarSugestao(idCliente, tipo) : null;
    setLanc(aplicarTipo(lanc, tipo, s));
  };

  const confirmar = async () => {
    if (!lanc || !idCliente) return;
    const msg = validarLancamento(lanc);
    if (msg) return setErro(msg);
    setOcupado(true);
    try {
      const falha = await gravar(idCliente, lanc);
      if (falha) return setErro(falha);
      setAviso('Lançamento gravado com sucesso.');
      limpar();
    } finally {
      setOcupado(false);
    }
  };

  const nomeTipo = (c: number) => tipos.find((t) => t.value === c)?.label ?? String(c);
  const nomeMeio = (c: number) => meios.find((t) => t.value === c)?.label ?? String(c);
  const visiveis = camposVisiveis(lanc?.tipoSpc ?? null);

  return (
    <Box sx={{ p: { xs: 1, sm: 2 } }}>
      <Typography variant="h6" sx={{ mb: 2 }}>Cliente SPC</Typography>
      {erro && <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }} onClose={() => setErro(null)}>{erro}</Alert>}

      <Paper sx={{ p: 2, mb: 2 }}>
        <Grid container spacing={2} sx={{ alignItems: 'center' }}>
          <Grid size={{ xs: 12, sm: 7 }}>
            <Lookup tipo="cliente" label="Cliente" required value={idCliente} disabled={!!dados}
              onChange={(id) => setIdCliente(id as number | null)} />
          </Grid>
          <Grid size={{ xs: 12, sm: 2 }}>
            <Button variant="contained" fullWidth disabled={!!dados || ocupado} onClick={ir}>Ir</Button>
          </Grid>
          <Grid size={{ xs: 12, sm: 3 }}>
            <TextField label="Conceito atual" size="small" fullWidth value={dados?.conceitoAtual ?? ''}
              slotProps={{ input: { readOnly: true } }} />
          </Grid>
        </Grid>
      </Paper>

      {dados && (
        <TableContainer component={Paper} sx={{ mb: 2, overflowX: 'auto' }}>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>Tipo</TableCell>
                <TableCell>Data</TableCell>
                <TableCell>Meio</TableCell>
                <TableCell>Observação</TableCell>
                <TableCell>Usuário</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {dados.historico.length === 0 ? (
                <TableRow><TableCell colSpan={5}>{MSG_HISTORICO_VAZIO}</TableCell></TableRow>
              ) : (
                dados.historico.map((h) => (
                  <TableRow key={h.idClienteSpc}>
                    <TableCell>{nomeTipo(h.tipoSpc)}</TableCell>
                    <TableCell>{dataCurta(h.data)}</TableCell>
                    <TableCell>{nomeMeio(h.meioSpc)}</TableCell>
                    <TableCell>{h.observacao}</TableCell>
                    <TableCell>{h.usuario}</TableCell>
                  </TableRow>
                ))
              )}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      {lanc && (
        <Paper sx={{ p: 2 }}>
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 4 }}>
              <TextField select label="Tipo" size="small" fullWidth required value={lanc.tipoSpc ?? ''}
                onChange={(e) => trocarTipo(e.target.value === '' ? null : Number(e.target.value))}>
                {tipos.map((t) => <MenuItem key={t.value} value={t.value}>{t.label}</MenuItem>)}
              </TextField>
            </Grid>
            <Grid size={{ xs: 6, sm: 4 }}>
              <TextField label="Data" size="small" fullWidth value={dataCurta(lanc.data)} slotProps={{ input: { readOnly: true } }} />
            </Grid>
            <Grid size={{ xs: 6, sm: 4 }}>
              <TextField label="Meio" size="small" fullWidth value={nomeMeio(lanc.meioSpc)} slotProps={{ input: { readOnly: true } }} />
            </Grid>
            {visiveis.restricao && (
              <Grid size={{ xs: 12 }}>
                <FormControlLabel label="Possui restrição financeira"
                  control={<Checkbox checked={lanc.restricao} onChange={(e) => setLanc({ ...lanc, restricao: e.target.checked })} />} />
              </Grid>
            )}
            {visiveis.conceito && (
              <Grid size={{ xs: 12, sm: 6 }}>
                <Lookup tipo="clienteConceito" label="Conceito" value={lanc.idConceito}
                  onChange={(id) => setLanc({ ...lanc, idConceito: id as number | null })} />
              </Grid>
            )}
            <Grid size={{ xs: 12 }}>
              <TextField label="Observação" size="small" fullWidth multiline minRows={3} value={lanc.observacao}
                onChange={(e) => setLanc({ ...lanc, observacao: e.target.value })} />
            </Grid>
            <Grid size={{ xs: 12 }} sx={{ display: 'flex', gap: 1, justifyContent: 'flex-end' }}>
              <Button onClick={limpar} disabled={ocupado}>Cancelar</Button>
              <Button variant="contained" onClick={confirmar} disabled={ocupado}>Confirmar</Button>
            </Grid>
          </Grid>
        </Paper>
      )}

      <Snackbar open={!!aviso} autoHideDuration={4000} onClose={() => setAviso(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}>
        <Alert severity="success" onClose={() => setAviso(null)}>{aviso}</Alert>
      </Snackbar>
    </Box>
  );
};

export default FClienteSpc;
