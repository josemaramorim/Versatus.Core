import React, { useEffect, useState } from 'react';
import {
  Alert,
  Box,
  Card,
  CardContent,
  Grid,
  Paper,
  Tab,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Tabs,
  TextField,
  Typography,
} from '@mui/material';
import { CadastroBasePage } from '../../../components/crud/CadastroBasePage';
import { useEnumOptions } from '../../../hooks/useEnums';
import { DocumentoCadastroConfig, ROTULO_PAGAR_RECEBER, ROTULO_SITUACAO } from './DocumentoCadastroConfig';
import { LOOKUP, useCampoPorId, useDescricoesLookup, useFormasCobranca } from './descricoes';
import { formatarData, formatarMoeda, formatarPercentual } from './formatacao';
import { ENUM_PAI, PAGAR_RECEBER } from './types';
import type { IDocumentoForm, IDocumentoParcela } from './types';

// Tela Documento financeiro — docs/spec_fdocumento.md (E4-T09a1: consulta). IDs UI-Dxx: spec §5.
// Tudo somente leitura nesta parte; a edição (Novo/Alterar/Excluir, edicao/*, Cancelar, Manutenção) é a E4-T09a2.

const config = new DocumentoCadastroConfig();

/** Campo de exibição: outlined, floating label, somente leitura. */
const Campo: React.FC<{ label: string; valor: React.ReactNode; multiline?: boolean }> = ({ label, valor, multiline }) => (
  <TextField
    label={label}
    value={valor ?? ''}
    variant="outlined"
    size="small"
    fullWidth
    multiline={multiline}
    minRows={multiline ? 3 : undefined}
    slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
  />
);

const useRotulosEnum = (idPai: number): Record<number, string> => {
  const { options } = useEnumOptions(idPai);
  return Object.fromEntries(options.map((o) => [o.value, o.label]));
};

interface IColuna<T> {
  titulo: string;
  valor: (linha: T) => React.ReactNode;
  direita?: boolean;
}

function Grade<T>({ linhas, colunas, vazio, selecionada, onSelecionar }: {
  linhas: T[];
  colunas: IColuna<T>[];
  vazio: string;
  selecionada?: number;
  onSelecionar?: (indice: number) => void;
}) {
  return (
    <TableContainer component={Paper} variant="outlined">
      <Table size="small">
        <TableHead>
          <TableRow>
            {colunas.map((c) => (
              <TableCell key={c.titulo} align={c.direita ? 'right' : 'left'} sx={{ fontWeight: 600 }}>
                {c.titulo}
              </TableCell>
            ))}
          </TableRow>
        </TableHead>
        <TableBody>
          {linhas.length === 0 ? (
            <TableRow>
              <TableCell colSpan={colunas.length} align="center" sx={{ color: 'text.secondary', py: 3 }}>
                {vazio}
              </TableCell>
            </TableRow>
          ) : (
            linhas.map((linha, i) => (
              <TableRow
                key={i}
                hover
                selected={selecionada === i}
                onClick={onSelecionar ? () => onSelecionar(i) : undefined}
                sx={onSelecionar ? { cursor: 'pointer' } : undefined}
              >
                {colunas.map((c) => (
                  <TableCell key={c.titulo} align={c.direita ? 'right' : 'left'}>
                    {c.valor(linha)}
                  </TableCell>
                ))}
              </TableRow>
            ))
          )}
        </TableBody>
      </Table>
    </TableContainer>
  );
}

const AbaPrincipal: React.FC<{ doc: IDocumentoForm }> = ({ doc }) => {
  const extra = { pagarReceber: String(doc.pagarReceber ?? PAGAR_RECEBER.Receber) };
  const operacao = useDescricoesLookup(LOOKUP.operacoes, [doc.idOperacao], extra);
  const tipo = useDescricoesLookup(LOOKUP.tiposDocumento, [doc.idTipoDocumento], extra);
  const indice = useDescricoesLookup(LOOKUP.indices, [doc.idIndiceEconomico]);
  const usuarios = useDescricoesLookup(LOOKUP.usuarios, [doc.idUsuarioInclusao, doc.idUsuarioAlteracao]);
  const entidade = useCampoPorId('/api/Entidade', doc.idEntidade, 'nome');
  const nome = (mapa: Record<number, string>, id: number | null) => (id ? mapa[id] ?? `#${id}` : '');

  return (
    <Grid container spacing={2}>
      <Grid size={{ xs: 12, sm: 4 }}><Campo label="Ação" valor={ROTULO_PAGAR_RECEBER[doc.pagarReceber ?? 0]} /></Grid>
      <Grid size={{ xs: 12, sm: 8 }}><Campo label="Operação" valor={nome(operacao, doc.idOperacao)} /></Grid>
      <Grid size={{ xs: 12, sm: 8 }}><Campo label="Entidade" valor={entidade} /></Grid>
      <Grid size={{ xs: 12, sm: 4 }}><Campo label="Situação" valor={ROTULO_SITUACAO[doc.idSituacao ?? 0]} /></Grid>
      <Grid size={{ xs: 12, sm: 5 }}><Campo label="Tipo" valor={nome(tipo, doc.idTipoDocumento)} /></Grid>
      <Grid size={{ xs: 12, sm: 4 }}><Campo label="Número" valor={doc.numeroDocumento} /></Grid>
      <Grid size={{ xs: 12, sm: 3 }}><Campo label="Emissão" valor={formatarData(doc.dataEmissao)} /></Grid>
      <Grid size={{ xs: 12, sm: 3 }}><Campo label="Valor total" valor={formatarMoeda(doc.valor)} /></Grid>
      <Grid size={{ xs: 12, sm: 3 }}><Campo label="Valor parcelado" valor={formatarMoeda(doc.valorParcelado)} /></Grid>
      <Grid size={{ xs: 12, sm: 2 }}><Campo label="Valor liquidado" valor={formatarMoeda(doc.valorLiquidado)} /></Grid>
      <Grid size={{ xs: 12, sm: 2 }}><Campo label="Valor cancelado" valor={formatarMoeda(doc.valorCancelado)} /></Grid>
      <Grid size={{ xs: 12, sm: 2 }}><Campo label="Valor revertido" valor={formatarMoeda(doc.valorRevertido)} /></Grid>
      <Grid size={{ xs: 12, sm: 6 }}><Campo label="Índice econômico" valor={nome(indice, doc.idIndiceEconomico)} /></Grid>
      {/* UI-D05: número cedente só em documento a pagar. */}
      {doc.pagarReceber === PAGAR_RECEBER.Pagar && (
        <Grid size={{ xs: 12, sm: 6 }}><Campo label="Número cedente" valor={doc.numeroCedente} /></Grid>
      )}
      <Grid size={{ xs: 12 }}><Campo label="Histórico" valor={doc.historico} multiline /></Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <Campo label="Inclusão" valor={[nome(usuarios, doc.idUsuarioInclusao), formatarData(doc.dataInclusao)].filter(Boolean).join(' — ')} />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <Campo label="Alteração" valor={[nome(usuarios, doc.idUsuarioAlteracao), formatarData(doc.dataAlteracao)].filter(Boolean).join(' — ')} />
      </Grid>
    </Grid>
  );
};

const AbaParcela: React.FC<{ doc: IDocumentoForm }> = ({ doc }) => {
  const [selecionada, setSelecionada] = useState(0);
  const condicao = useCampoPorId('/api/CondicaoPagamento', doc.idCondicaoPagamento, 'descricao');
  const portadores = useDescricoesLookup(LOOKUP.portadores, doc.parcelas.map((p) => p.idPortador));
  const formas = useFormasCobranca();
  const tipoMovimento = useRotulosEnum(ENUM_PAI.tipoMovimento);
  const parcela: IDocumentoParcela | undefined = doc.parcelas[selecionada];

  useEffect(() => setSelecionada(0), [doc.idDocumento]);

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
      <Grid container spacing={2}>
        <Grid size={{ xs: 12, sm: 6 }}><Campo label="Condição de pagamento" valor={condicao} /></Grid>
      </Grid>
      <Grade
        linhas={doc.parcelas}
        vazio="Nenhuma parcela."
        selecionada={selecionada}
        onSelecionar={setSelecionada}
        colunas={[
          { titulo: 'Nº', valor: (p) => p.numeroParcela },
          { titulo: 'Vencimento', valor: (p) => formatarData(p.dataVencimento) },
          { titulo: 'Valor', valor: (p) => formatarMoeda(p.valor), direita: true },
          { titulo: 'Portador', valor: (p) => portadores[p.idPortador] ?? `#${p.idPortador}` },
          { titulo: 'Forma de cobrança', valor: (p) => formas[p.idFormaCobranca] ?? `#${p.idFormaCobranca}` },
          { titulo: 'Situação', valor: (p) => ROTULO_SITUACAO[p.idSituacao] ?? '' },
          { titulo: 'Liquidado', valor: (p) => formatarMoeda(p.valorLiquidado), direita: true },
          { titulo: 'Cancelado', valor: (p) => formatarMoeda(p.valorCancelado), direita: true },
          { titulo: 'Boleto', valor: (p) => (p.boleto?.boleto ? 'Sim' : 'Não') },
        ]}
      />
      <Typography variant="subtitle2" sx={{ fontWeight: 600 }}>
        Movimento{parcela ? ` — parcela ${parcela.numeroParcela}` : ''}
      </Typography>
      <Grade
        linhas={parcela?.movimentos ?? []}
        vazio="Nenhum movimento."
        colunas={[
          { titulo: 'Id movto.', valor: (m) => m.idDocumentoMovto },
          { titulo: 'Id origem', valor: (m) => m.idOrigem },
          { titulo: 'Tipo', valor: (m) => tipoMovimento[m.tipoMovimento] ?? m.tipoMovimento },
          { titulo: 'Data', valor: (m) => formatarData(m.dataMovimento) },
          { titulo: 'Valor', valor: (m) => formatarMoeda(m.valor), direita: true },
          { titulo: 'Vlr. movimento', valor: (m) => formatarMoeda(m.valorMovimento), direita: true },
          { titulo: 'Vlr. movto. convertido', valor: (m) => formatarMoeda(m.valorMovimentoConvertido), direita: true },
          { titulo: 'Vlr. variação cambial', valor: (m) => formatarMoeda(m.variacaoCambial), direita: true },
          { titulo: 'Valor convertido', valor: (m) => formatarMoeda(m.valorConvertido), direita: true },
        ]}
      />
    </Box>
  );
};

const AbaTributo: React.FC<{ doc: IDocumentoForm }> = ({ doc }) => {
  const tributos = useDescricoesLookup(LOOKUP.tributos, doc.tributos.map((t) => t.idTributo));
  return (
    <Grade
      linhas={doc.tributos}
      vazio="Nenhum tributo."
      colunas={[
        { titulo: 'Tributo', valor: (t) => tributos[t.idTributo] ?? `#${t.idTributo}` },
        { titulo: 'Base de cálculo', valor: (t) => formatarMoeda(t.baseCalculo), direita: true },
        { titulo: 'Percentual', valor: (t) => formatarPercentual(t.percentual), direita: true },
        { titulo: 'Valor', valor: (t) => formatarMoeda(t.valor), direita: true },
      ]}
    />
  );
};

const AbaItemFinanceiro: React.FC<{ doc: IDocumentoForm }> = ({ doc }) => {
  const itens = useDescricoesLookup(LOOKUP.itensFinanceiros, doc.itensFinanceiros.map((i) => i.idItemFinanceiro));
  const aplicar = useRotulosEnum(ENUM_PAI.aplicar);
  const aplicacao = useRotulosEnum(ENUM_PAI.aplicacao);
  return (
    <Grade
      linhas={doc.itensFinanceiros}
      vazio="Nenhum item financeiro."
      colunas={[
        { titulo: 'Item financeiro', valor: (i) => itens[i.idItemFinanceiro] ?? `#${i.idItemFinanceiro}` },
        { titulo: 'Aplicar', valor: (i) => aplicar[i.idAplicar] ?? i.idAplicar },
        { titulo: 'Onde aplicar', valor: (i) => aplicacao[i.idAplicacao] ?? i.idAplicacao },
        { titulo: 'Dias', valor: (i) => i.dias ?? '', direita: true },
        { titulo: 'Valor', valor: (i) => formatarMoeda(i.valor), direita: true },
        { titulo: 'Aplicar comissão', valor: (i) => (i.aplicarComissao ? 'Sim' : 'Não') },
      ]}
    />
  );
};

const AbaComissionado: React.FC<{ doc: IDocumentoForm }> = ({ doc }) => {
  const comissionados = useDescricoesLookup(LOOKUP.comissionados, doc.comissionados.map((c) => c.idComissionado));
  return (
    <Grade
      linhas={doc.comissionados}
      vazio="Nenhum comissionado."
      colunas={[
        { titulo: 'Comissionado', valor: (c) => comissionados[c.idComissionado] ?? `#${c.idComissionado}` },
        { titulo: 'Percentual', valor: (c) => formatarPercentual(c.percentual), direita: true },
      ]}
    />
  );
};

const AbaCartao: React.FC<{ doc: IDocumentoForm }> = ({ doc }) => {
  const bandeiras = useDescricoesLookup(LOOKUP.bandeiras, [doc.cartao?.idBandeiraCartao]);
  const tipoCartao = useRotulosEnum(ENUM_PAI.tipoCartao);
  const cartao = doc.cartao;
  if (!cartao) return <Typography color="text.secondary">Sem dados do cartão.</Typography>;
  return (
    <Grid container spacing={2}>
      <Grid size={{ xs: 12, sm: 6 }}><Campo label="Bandeira" valor={bandeiras[cartao.idBandeiraCartao] ?? `#${cartao.idBandeiraCartao}`} /></Grid>
      <Grid size={{ xs: 12, sm: 6 }}><Campo label="Número de autorização" valor={cartao.numeroAutorizacao} /></Grid>
      <Grid size={{ xs: 12, sm: 6 }}><Campo label="Tipo do cartão" valor={tipoCartao[cartao.tipoCartao] ?? cartao.tipoCartao} /></Grid>
      <Grid size={{ xs: 12, sm: 6 }}><Campo label="Taxa" valor={formatarPercentual(cartao.taxa)} /></Grid>
    </Grid>
  );
};

/** Consulta do documento (E4-T09a1): cabeçalho e abas do FDocumento, somente leitura. */
export const DocumentoConsulta: React.FC<{ doc: IDocumentoForm }> = ({ doc }) => {
  // UI-D09 / UI-D10: comissionado só a receber; cartão só movimento de cartão. UI-D11: rateio oculto (MOD-02).
  const abas = [
    { id: 'principal', titulo: 'Principal', conteudo: <AbaPrincipal doc={doc} /> },
    { id: 'parcela', titulo: 'Parcela', conteudo: <AbaParcela doc={doc} /> },
    { id: 'tributo', titulo: 'Tributo', conteudo: <AbaTributo doc={doc} /> },
    { id: 'item', titulo: 'Item financeiro', conteudo: <AbaItemFinanceiro doc={doc} /> },
    ...(doc.pagarReceber === PAGAR_RECEBER.Receber
      ? [{ id: 'comissionado', titulo: 'Comissionado', conteudo: <AbaComissionado doc={doc} /> }]
      : []),
    ...(doc.pagarReceber === PAGAR_RECEBER.MovimentoCartao
      ? [{ id: 'cartao', titulo: 'Movimento cartão', conteudo: <AbaCartao doc={doc} /> }]
      : []),
  ];
  const [aba, setAba] = useState('principal');
  const atual = abas.find((a) => a.id === aba) ?? abas[0];

  return (
    <Card variant="outlined">
      <CardContent>
        <Alert severity="info" sx={{ mb: 2 }}>
          Consulta do documento {doc.numeroDocumento || `#${doc.idDocumento}`}. A edição chega na próxima entrega.
        </Alert>
        <Tabs value={atual.id} onChange={(_, valor) => setAba(valor)} variant="scrollable" sx={{ mb: 2 }}>
          {abas.map((a) => (
            <Tab key={a.id} value={a.id} label={a.titulo} />
          ))}
        </Tabs>
        {atual.conteudo}
      </CardContent>
    </Card>
  );
};

export const FDocumento: React.FC = () => (
  <CadastroBasePage<IDocumentoForm>
    config={config}
    renderForm={(_modo, registro) => <DocumentoConsulta doc={registro} />}
  />
);

export default FDocumento;
