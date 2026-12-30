import React, { useMemo, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Checkbox,
  CircularProgress,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  FormControlLabel,
  Grid,
  IconButton,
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
  TableRow,
  TextField,
  Typography,
} from '@mui/material';
import { DialogoResponsivo } from '../../../components/common/DialogoResponsivo';
import { Trash2 } from 'lucide-react';
import { Lookup } from '../../../components/common/Lookup';
import { LOOKUP, useCampoPorId, useFormasCobranca } from './descricoes';
import { editar, hoje, paraEdicao } from './edicao';
import type { IItemFinanceiroEdicao } from './edicao';
import { formatarData, formatarMoeda } from './formatacao';
import {
  MSG_ACOES,
  avisoBoletoRemessa,
  avisoDataFutura,
  cancelamentoSchema,
  cancelarParcelas,
  corpoManutencao,
  gravarManutencao,
  parcelaEditavel,
  parcelaParaManutencao,
  parcelasCancelaveis,
  pendenteParcela,
  recusaMarcarBoleto,
} from './acoes';
import type { IParcelaManutencao } from './acoes';
import { PAGAR_RECEBER } from './types';
import type { IDocumentoForm } from './types';

// Diálogos das ações do documento aberto — docs/spec_fdocumento.md §5.5 (E4-T09a3).

interface IAcaoProps {
  doc: IDocumentoForm;
  aberto: boolean;
  onFechar: () => void;
  /** Chamado depois de gravar: a tela recarrega o documento. */
  onConcluido: (mensagem: string) => void;
}

const ErroAlerta: React.FC<{ mensagem: string | null; onClose: () => void }> = ({ mensagem, onClose }) =>
  mensagem ? (
    <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }} onClose={onClose}>
      {mensagem}
    </Alert>
  ) : null;

// ---- Cancelar parcelas (FCancelaDocumentoFinanceiro) ------------------------------------------------

export const CancelarParcelasDialog: React.FC<IAcaoProps> = ({ doc, aberto, onFechar, onConcluido }) => {
  const [dataMovimento, setDataMovimento] = useState(hoje());
  const [motivo, setMotivo] = useState('');
  const [marcadas, setMarcadas] = useState<number[]>([]);
  const [erro, setErro] = useState<string | null>(null);
  const [gravando, setGravando] = useState(false);
  const formas = useFormasCobranca();
  const nomeEntidade = useCampoPorId('/api/Entidade', doc.idEntidade, 'nome');
  const parcelas = parcelasCancelaveis(doc);
  const aviso = useMemo(() => avisoBoletoRemessa(doc, nomeEntidade), [doc, nomeEntidade]);
  const dataFutura = avisoDataFutura('movimento', dataMovimento, hoje());

  const alternar = (id: number) =>
    setMarcadas((atual) => (atual.includes(id) ? atual.filter((x) => x !== id) : [...atual, id]));

  const confirmar = async () => {
    const dados = { dataMovimento, motivo, parcelas: marcadas };
    const validacao = cancelamentoSchema.safeParse(dados);
    if (!validacao.success) {
      setErro(validacao.error.issues[0].message);
      return;
    }
    if (!window.confirm(MSG_ACOES.confirmarCancelamento)) return;
    setGravando(true);
    const r = await cancelarParcelas(doc.idDocumento, dados);
    setGravando(false);
    if (r.ok) onConcluido('Cancelamento gravado.');
    else setErro(r.mensagem);
  };

  return (
    <DialogoResponsivo open={aberto} onClose={gravando ? undefined : onFechar} maxWidth="lg" fullWidth>
      <DialogTitle>Cancelar parcelas — documento {doc.numeroDocumento || `#${doc.idDocumento}`}</DialogTitle>
      <DialogContent dividers>
        <ErroAlerta mensagem={erro} onClose={() => setErro(null)} />
        {aviso && (
          <Alert severity="warning" sx={{ mb: 2, whiteSpace: 'pre-line' }}>
            {aviso}
          </Alert>
        )}
        <Grid container spacing={2} sx={{ mb: 2 }}>
          <Grid size={{ xs: 12, sm: 4 }}>
            <TextField
              label="Data do movimento"
              type="date"
              value={dataMovimento}
              variant="outlined"
              size="small"
              fullWidth
              required
              helperText={dataFutura ?? undefined}
              onChange={(e) => setDataMovimento(e.target.value)}
              slotProps={{ inputLabel: { shrink: true } }}
            />
          </Grid>
          <Grid size={{ xs: 12, sm: 8 }}>
            <TextField
              label="Motivo"
              value={motivo}
              variant="outlined"
              size="small"
              fullWidth
              required
              multiline
              minRows={2}
              onChange={(e) => setMotivo(e.target.value)}
            />
          </Grid>
        </Grid>
        <TableContainer component={Paper} variant="outlined">
          <Table size="small">
            <TableHead>
              <TableRow>
                {['', 'Nº', 'Vencimento', 'Valor', 'Pendente', 'Forma de cobrança', 'Data de cobrança', 'Complemento'].map((c) => (
                  <TableCell key={c} sx={{ fontWeight: 600 }}>
                    {c}
                  </TableCell>
                ))}
              </TableRow>
            </TableHead>
            <TableBody>
              {parcelas.map((p) => (
                <TableRow key={p.idDocumentoParcela} hover onClick={() => alternar(p.idDocumentoParcela)} sx={{ cursor: 'pointer' }}>
                  <TableCell padding="checkbox">
                    <Checkbox size="small" checked={marcadas.includes(p.idDocumentoParcela)} />
                  </TableCell>
                  <TableCell>{p.numeroParcela}</TableCell>
                  <TableCell>{formatarData(p.dataVencimento)}</TableCell>
                  <TableCell>{formatarMoeda(p.valor)}</TableCell>
                  <TableCell>{formatarMoeda(pendenteParcela(p))}</TableCell>
                  <TableCell>{formas[p.idFormaCobranca] ?? p.idFormaCobranca}</TableCell>
                  <TableCell>{formatarData(p.dataCobranca)}</TableCell>
                  <TableCell>{p.complemento}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      </DialogContent>
      <DialogActions>
        <Button onClick={onFechar} disabled={gravando}>
          Fechar
        </Button>
        <Button
          variant="contained"
          color="error"
          onClick={() => void confirmar()}
          disabled={gravando}
          startIcon={gravando ? <CircularProgress size={16} /> : undefined}
        >
          Cancelar parcelas
        </Button>
      </DialogActions>
    </DialogoResponsivo>
  );
};

// ---- Manutenção (FDocumentoManutencao) --------------------------------------------------------------

export const ManutencaoDialog: React.FC<IAcaoProps & { tipoSequencial: boolean }> = ({
  doc,
  aberto,
  onFechar,
  onConcluido,
  tipoSequencial,
}) => {
  const edicao = useMemo(() => paraEdicao(doc), [doc]);
  const originais = useMemo(() => doc.parcelas.map(parcelaParaManutencao), [doc]);
  const [numeroDocumento, setNumeroDocumento] = useState(doc.numeroDocumento);
  const [numeroCedente, setNumeroCedente] = useState(doc.numeroCedente);
  const [historico, setHistorico] = useState(doc.historico);
  const [parcelas, setParcelas] = useState<IParcelaManutencao[]>(originais);
  const [itens, setItens] = useState<IItemFinanceiroEdicao[]>(edicao.itensFinanceiros);
  const [selecionada, setSelecionada] = useState<number | null>(
    doc.parcelas.find(parcelaEditavel)?.idDocumentoParcela ?? null,
  );
  const [novoItem, setNovoItem] = useState<number | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [gravando, setGravando] = useState(false);
  const formas = useFormasCobranca();

  const parcelaDoc = doc.parcelas.find((p) => p.idDocumentoParcela === selecionada) ?? null;
  const atual = parcelas.find((p) => p.idDocumentoParcela === selecionada) ?? null;
  const editavel = parcelaDoc ? parcelaEditavel(parcelaDoc) : false;

  const mudarParcela = (parcial: Partial<IParcelaManutencao>) =>
    setParcelas((lista) => lista.map((p) => (p.idDocumentoParcela === selecionada ? { ...p, ...parcial } : p)));

  const mudarBoleto = (novo: boolean) => {
    if (!atual) return;
    const recusa = recusaMarcarBoleto(atual.boleto, novo);
    if (recusa) {
      setErro(recusa);
      return;
    }
    // Boleto desligado: a remessa vai junto (o servidor limpa os dados do boleto e da remessa).
    mudarParcela(novo ? { boleto: true } : { boleto: false, remessa: false });
  };

  const incluirItem = async () => {
    if (!novoItem) return;
    const r = await editar('item-financeiro/adicionar', { documento: { ...edicao, itensFinanceiros: itens }, id: novoItem });
    setNovoItem(null);
    if (r.ok) setItens(r.documento.itensFinanceiros);
    else setErro(r.mensagem);
  };

  const gravar = async () => {
    setGravando(true);
    setErro(null);
    const corpo = corpoManutencao({ numeroDocumento, numeroCedente, historico }, originais, parcelas, edicao.itensFinanceiros, itens);
    const r = await gravarManutencao(doc.idDocumento, corpo);
    setGravando(false);
    if (r.ok) onConcluido('Manutenção gravada.');
    else setErro(r.mensagem);
  };

  const texto = (label: string, campo: keyof IParcelaManutencao, largura = 6) => (
    <Grid size={{ xs: 12, sm: largura }}>
      <TextField
        label={label}
        value={(atual?.[campo] as string | null) ?? ''}
        variant="outlined"
        size="small"
        fullWidth
        disabled={!editavel}
        onChange={(e) => mudarParcela({ [campo]: e.target.value || null } as Partial<IParcelaManutencao>)}
      />
    </Grid>
  );

  return (
    <DialogoResponsivo open={aberto} onClose={gravando ? undefined : onFechar} maxWidth="lg" fullWidth>
      <DialogTitle>Manutenção — documento {doc.numeroDocumento || `#${doc.idDocumento}`}</DialogTitle>
      <DialogContent dividers>
        <ErroAlerta mensagem={erro} onClose={() => setErro(null)} />
        <Grid container spacing={2} sx={{ mb: 3 }}>
          <Grid size={{ xs: 12, sm: 4 }}>
            {/* Tipo sequencial: o número não muda (trava do servidor, E4-T07c). */}
            <TextField
              label="Número"
              value={numeroDocumento}
              variant="outlined"
              size="small"
              fullWidth
              required={!tipoSequencial}
              onChange={(e) => setNumeroDocumento(e.target.value)}
              slotProps={{ input: { readOnly: tipoSequencial }, htmlInput: { maxLength: 20 } }}
            />
          </Grid>
          {doc.pagarReceber === PAGAR_RECEBER.Pagar && (
            <Grid size={{ xs: 12, sm: 4 }}>
              <TextField
                label="Número cedente"
                value={numeroCedente}
                variant="outlined"
                size="small"
                fullWidth
                onChange={(e) => setNumeroCedente(e.target.value)}
              />
            </Grid>
          )}
          <Grid size={{ xs: 12 }}>
            <TextField
              label="Histórico"
              value={historico}
              variant="outlined"
              size="small"
              fullWidth
              multiline
              minRows={2}
              onChange={(e) => setHistorico(e.target.value)}
            />
          </Grid>
        </Grid>

        <Typography variant="subtitle2" sx={{ mb: 1 }}>
          Parcelas
        </Typography>
        <TableContainer component={Paper} variant="outlined" sx={{ mb: 2 }}>
          <Table size="small">
            <TableHead>
              <TableRow>
                {['Nº', 'Vencimento', 'Valor', 'Pendente', 'Boleto', 'Remessa'].map((c) => (
                  <TableCell key={c} sx={{ fontWeight: 600 }}>
                    {c}
                  </TableCell>
                ))}
              </TableRow>
            </TableHead>
            <TableBody>
              {doc.parcelas.map((p) => {
                const m = parcelas.find((x) => x.idDocumentoParcela === p.idDocumentoParcela);
                return (
                  <TableRow
                    key={p.idDocumentoParcela}
                    hover
                    selected={p.idDocumentoParcela === selecionada}
                    onClick={() => setSelecionada(p.idDocumentoParcela)}
                    sx={{ cursor: 'pointer', opacity: parcelaEditavel(p) ? 1 : 0.6 }}
                  >
                    <TableCell>{p.numeroParcela}</TableCell>
                    <TableCell>{formatarData(p.dataVencimento)}</TableCell>
                    <TableCell>{formatarMoeda(p.valor)}</TableCell>
                    <TableCell>{formatarMoeda(pendenteParcela(p))}</TableCell>
                    <TableCell>{m?.boleto ? 'Sim' : 'Não'}</TableCell>
                    <TableCell>{m?.remessa ? 'Sim' : 'Não'}</TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </TableContainer>

        {atual && (
          <Box sx={{ mb: 3 }}>
            {!editavel && (
              <Alert severity="info" sx={{ mb: 2 }}>
                Só parcela Aberta ou Liquidada parcial pode ser alterada.
              </Alert>
            )}
            <Grid container spacing={2}>
              <Grid size={{ xs: 12, sm: 3 }}>
                <FormControlLabel
                  label="Boleto"
                  control={
                    <Checkbox checked={atual.boleto} disabled={!editavel} onChange={(e) => mudarBoleto(e.target.checked)} />
                  }
                />
                <FormControlLabel
                  label="Remessa"
                  control={
                    <Checkbox
                      checked={atual.remessa}
                      disabled={!editavel || !atual.boleto}
                      onChange={(e) => mudarParcela({ remessa: e.target.checked })}
                    />
                  }
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 3 }}>
                <FormControlLabel
                  label="À vista"
                  control={
                    <Checkbox
                      checked={Boolean(atual.aVista)}
                      disabled={!editavel}
                      onChange={(e) => mudarParcela({ aVista: e.target.checked })}
                    />
                  }
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 3 }}>
                <Lookup tipo="portador"
                  label="Portador"
                  endpoint={LOOKUP.portadores}
                  value={atual.idPortador || null}
                  required
                  disabled={!editavel}
                  onChange={(id) => mudarParcela({ idPortador: id ?? 0 })}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 3 }}>
                <FormControl fullWidth size="small" required disabled={!editavel}>
                  <InputLabel>Forma de cobrança</InputLabel>
                  <Select
                    label="Forma de cobrança"
                    value={atual.idFormaCobranca || ''}
                    onChange={(e) => mudarParcela({ idFormaCobranca: Number(e.target.value) })}
                  >
                    {Object.entries(formas).map(([id, descricao]) => (
                      <MenuItem key={id} value={Number(id)}>
                        {descricao}
                      </MenuItem>
                    ))}
                  </Select>
                </FormControl>
              </Grid>
              <Grid size={{ xs: 12, sm: 2 }}>
                <TextField
                  label="Banco"
                  value={atual.idBanco ?? ''}
                  variant="outlined"
                  size="small"
                  fullWidth
                  disabled={!editavel}
                  onChange={(e) => {
                    const v = e.target.value.replace(/\D/g, '');
                    mudarParcela({ idBanco: v ? Number(v) : null });
                  }}
                />
              </Grid>
              {texto('Agência', 'numeroAgencia', 2)}
              {texto('Dígito', 'digitoAgencia', 1)}
              {texto('Conta corrente', 'contaCorrente', 3)}
              {texto('Dígito', 'digitoConta', 1)}
              {texto('Tipo de conta', 'tipoConta', 3)}
              {texto('Favorecido', 'favorecido', 8)}
              {texto('CPF/CNPJ do favorecido', 'cpfCnpjFavorecido', 4)}
              {texto('Complemento', 'complemento', 12)}
            </Grid>
          </Box>
        )}

        <Typography variant="subtitle2" sx={{ mb: 1 }}>
          Itens financeiros
        </Typography>
        <TableContainer component={Paper} variant="outlined" sx={{ mb: 1 }}>
          <Table size="small">
            <TableHead>
              <TableRow>
                {['Item financeiro', 'Dias', 'Valor', ''].map((c) => (
                  <TableCell key={c} sx={{ fontWeight: 600 }}>
                    {c}
                  </TableCell>
                ))}
              </TableRow>
            </TableHead>
            <TableBody>
              {itens.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={4} align="center" sx={{ color: 'text.secondary', py: 2 }}>
                    Nenhum item financeiro.
                  </TableCell>
                </TableRow>
              ) : (
                itens.map((item, i) => (
                  <TableRow key={item.idItemFinanceiro}>
                    <TableCell sx={{ minWidth: 240 }}>
                      <Lookup tipo="itemFinanceiro"
                        label="Item"
                        endpoint={LOOKUP.itensFinanceiros}
                        value={item.idItemFinanceiro}
                        disabled
                        onChange={() => undefined}
                      />
                    </TableCell>
                    <TableCell sx={{ width: 110 }}>
                      <TextField
                        label="Dias"
                        size="small"
                        value={item.dias ?? ''}
                        onChange={(e) => {
                          const v = e.target.value.replace(/\D/g, '');
                          setItens(itens.map((x, j) => (j === i ? { ...x, dias: v ? Number(v) : null } : x)));
                        }}
                      />
                    </TableCell>
                    <TableCell sx={{ width: 150 }}>
                      <TextField
                        label="Valor"
                        size="small"
                        value={item.valor}
                        onChange={(e) => {
                          const v = Number(e.target.value.replace(',', '.'));
                          if (!Number.isNaN(v)) setItens(itens.map((x, j) => (j === i ? { ...x, valor: v } : x)));
                        }}
                        slotProps={{ htmlInput: { inputMode: 'decimal' } }}
                      />
                    </TableCell>
                    <TableCell align="right">
                      <IconButton
                        size="small"
                        color="error"
                        title="Remover item"
                        onClick={() => setItens(itens.filter((_, j) => j !== i))}
                      >
                        <Trash2 size={16} />
                      </IconButton>
                    </TableCell>
                  </TableRow>
                ))
              )}
            </TableBody>
          </Table>
        </TableContainer>
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center', maxWidth: 520 }}>
          <Box sx={{ flex: 1 }}>
            <Lookup tipo="itemFinanceiro" label="Incluir item financeiro" endpoint={LOOKUP.itensFinanceiros} value={novoItem} onChange={(id) => setNovoItem(id)} />
          </Box>
          <Button variant="outlined" disabled={!novoItem} onClick={() => void incluirItem()}>
            Incluir
          </Button>
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onFechar} disabled={gravando}>
          Fechar
        </Button>
        <Button
          variant="contained"
          onClick={() => void gravar()}
          disabled={gravando}
          startIcon={gravando ? <CircularProgress size={16} /> : undefined}
        >
          Gravar manutenção
        </Button>
      </DialogActions>
    </DialogoResponsivo>
  );
};
