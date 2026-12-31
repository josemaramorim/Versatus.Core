// Papel Cliente, parte 1 — docs/spec_entidade_cliente_parte1.md v1.0 (PX-26 / RV-31); parte 2 (as cinco grades) —
// docs/spec_entidade_cliente_parte2.md v1.0.
import React, { useEffect, useState } from 'react';
import {
  Alert,
  Box,
  Checkbox,
  CircularProgress,
  FormControl,
  FormControlLabel,
  Grid,
  InputLabel,
  MenuItem,
  Select,
  Tab,
  Tabs,
  TextField,
} from '@mui/material';
import { Controller, useFormContext } from 'react-hook-form';
import type { IEntidadeForm } from '../types';
import { Lookup } from '../../../../components/common/Lookup/Lookup';
import { buscaPaginada, type TipoLookup } from '../../../../components/common/Lookup/catalogo';
import type { BuscaLookup } from '../../../../components/common/Lookup/tipos';
import { useEnumOptions } from '../../../../hooks/useEnums';
import { buildApiEndpoint, getApiHeaders } from '../../../../config/api';
import {
  GRUPO_DIA_SEMANA,
  GRUPO_IMOVEL,
  GRUPO_TIPO_FRETE,
  DISPONIBILIDADE_AMBAS,
  DISPONIBILIDADE_RECEBIMENTO,
  campoBloqueado,
  clienteDoBackend,
  mostraComplemento,
  mostraProjeto,
  rotasAoTrocar,
  type IClienteForm,
} from '../cliente';
import { mostraParentes } from '../clienteListas';
import { BensGrade, CartoesGrade, FiliaisGrade, ParentesGrade, ReferenciasGrade, SociosGrade } from './ClienteListasGrades';

type Campo = keyof IClienteForm;

// CL-07: só condições de recebimento ou ambas (legado: filtro do lookup da condição no cliente).
const buscaRecebimento = buscaPaginada('/api/CondicaoPagamento', 'idCondicaoPagamento', 'descricao', {
  disponibilidade: String(DISPONIBILIDADE_RECEBIMENTO),
});
const buscaAmbas = buscaPaginada('/api/CondicaoPagamento', 'idCondicaoPagamento', 'descricao', {
  disponibilidade: String(DISPONIBILIDADE_AMBAS),
});
const buscaCondicaoCliente: BuscaLookup = async (texto) => {
  const [a, b] = await Promise.all([buscaRecebimento(texto), buscaAmbas(texto)]);
  const vistos = new Set<string>();
  return [...a, ...b].filter((x) => (vistos.has(String(x.id)) ? false : (vistos.add(String(x.id)), true)));
};

export const PapelClienteTab: React.FC<{ isBrowse: boolean; idEntidade: number }> = ({ isBrowse, idEntidade }) => {
  const { control, register, watch, getValues, setValue } = useFormContext<IEntidadeForm>();
  const cliente = watch('cliente');
  const fisica = mostraParentes(watch('tipoPessoa'));
  const [aba, setAba] = useState(0);
  const [erro, setErro] = useState<string | null>(null);

  // O papel é carregado uma vez por entidade: o formulário guarda o que o usuário mudar entre as abas.
  useEffect(() => {
    if (getValues('cliente')) return;
    let ativo = true;
    fetch(buildApiEndpoint(`/api/Entidade/${idEntidade || 0}/cliente`), { headers: getApiHeaders() })
      .then(async (r) => {
        if (!r.ok) throw new Error();
        const dados = clienteDoBackend(await r.json());
        // setValue, não resetField: o resetField do react-hook-form ignora campo ainda não registrado, e os campos
        // do cliente só se registram depois que os dados chegam — a aba ficava carregando para sempre.
        if (ativo) setValue('cliente', dados, { shouldDirty: false });
      })
      .catch(() => ativo && setErro('Não foi possível carregar os dados do cliente.'));
    return () => {
      ativo = false;
    };
  }, [idEntidade, getValues, setValue]);

  const frete = useEnumOptions(GRUPO_TIPO_FRETE).options;
  const dias = useEnumOptions(GRUPO_DIA_SEMANA).options;
  const imoveis = useEnumOptions(GRUPO_IMOVEL).options;

  if (erro) return <Box sx={{ p: 2 }}><Alert severity="error">{erro}</Alert></Box>;
  if (!cliente) return <Box sx={{ p: 3, textAlign: 'center' }}><CircularProgress size={28} /></Box>;

  const bloqueado = (c: Campo) => campoBloqueado(c, cliente, isBrowse);

  // CL-06: rota de venda e de cobrança preenchem as rotas vazias.
  const trocarRota = (campo: 'idRotaVenda' | 'idRotaCobranca', valor: number | null) => {
    const r = rotasAoTrocar(campo, valor, {
      idRotaVenda: getValues('cliente.idRotaVenda') ?? null,
      idRotaEntrega: getValues('cliente.idRotaEntrega') ?? null,
      idRotaCobranca: getValues('cliente.idRotaCobranca') ?? null,
    });
    setValue('cliente.idRotaVenda', r.idRotaVenda, { shouldDirty: true });
    setValue('cliente.idRotaEntrega', r.idRotaEntrega, { shouldDirty: true });
    setValue('cliente.idRotaCobranca', r.idRotaCobranca, { shouldDirty: true });
  };

  const lookup = (campo: Campo, tipo: TipoLookup, label: string, sm: number, extra: { buscar?: BuscaLookup; aoTrocar?: (v: number | null) => void } = {}) => (
    <Grid size={{ xs: 12, sm }}>
      <Controller
        name={`cliente.${campo}` as any}
        control={control}
        render={({ field }) => (
          <Lookup
            tipo={tipo}
            label={label}
            value={(field.value as number | null) ?? null}
            onChange={(id) => (extra.aoTrocar ? extra.aoTrocar(id as number | null) : field.onChange(id))}
            disabled={bloqueado(campo)}
            buscar={extra.buscar}
          />
        )}
      />
    </Grid>
  );

  const texto = (campo: Campo, label: string, sm: number, props: Record<string, unknown> = {}) => (
    <Grid size={{ xs: 12, sm }}>
      <TextField {...register(`cliente.${campo}` as any)} fullWidth label={label} disabled={bloqueado(campo)} {...props} />
    </Grid>
  );

  const numero = (campo: Campo, label: string, sm: number) => (
    <Grid size={{ xs: 12, sm }}>
      <Controller
        name={`cliente.${campo}` as any}
        control={control}
        render={({ field }) => (
          <TextField
            fullWidth
            type="number"
            label={label}
            disabled={bloqueado(campo)}
            value={field.value ?? ''}
            onChange={(e) => field.onChange(e.target.value === '' ? null : Number(e.target.value))}
            slotProps={{ htmlInput: { min: 0, step: '0.01' } }}
          />
        )}
      />
    </Grid>
  );

  // Regra 19: a lista vem do GLOTIPOENUMERADO; vazio = não informado.
  const enumerado = (campo: Campo, label: string, opcoes: { value: number; label: string }[], sm: number) => (
    <Grid size={{ xs: 12, sm }}>
      <Controller
        name={`cliente.${campo}` as any}
        control={control}
        render={({ field }) => (
          <FormControl fullWidth disabled={bloqueado(campo)}>
            <InputLabel>{label}</InputLabel>
            <Select
              label={label}
              value={opcoes.some((o) => o.value === field.value) ? field.value : ''}
              onChange={(e) => field.onChange(e.target.value === '' ? null : Number(e.target.value))}
            >
              <MenuItem value=""><em>Não informado</em></MenuItem>
              {opcoes.map((o) => (
                <MenuItem key={o.value} value={o.value}>{o.label}</MenuItem>
              ))}
            </Select>
          </FormControl>
        )}
      />
    </Grid>
  );

  const marca = (campo: Campo, label: string, sm = 4) => (
    <Grid size={{ xs: 12, sm }}>
      <Controller
        name={`cliente.${campo}` as any}
        control={control}
        render={({ field }) => (
          <FormControlLabel
            control={<Checkbox checked={!!field.value} onChange={(e) => field.onChange(e.target.checked)} disabled={bloqueado(campo)} />}
            label={label}
          />
        )}
      />
    </Grid>
  );

  const data = (v: string | null) => (v ? new Date(v).toLocaleDateString('pt-BR') : '');
  const hora = (v: string | null) => (v ? new Date(v).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }) : '');

  return (
    <Box sx={{ p: 2 }}>
      {/* Cabeçalho do papel */}
      <Grid container spacing={2}>
        {lookup('idCategoria', 'categoria', 'Categoria', 4)}
        {lookup('idClienteConceito', 'clienteConceito', 'Conceito', 4)}
        {texto('codigoAlternativo', 'Nº alternativo', 2, { slotProps: { htmlInput: { maxLength: 20 } } })}
        {texto('inscricaoProdutor', 'Inscrição produtor rural', 2, { slotProps: { htmlInput: { maxLength: 15 } } })}
        {marca('ativo', 'Ativo', 2)}
      </Grid>

      {!cliente.filialEditavel && cliente.avisoFilial && (
        <Alert severity="warning" sx={{ mt: 2 }}>{cliente.avisoFilial}</Alert>
      )}

      <Tabs value={aba} onChange={(_, v) => setAba(v)} variant="scrollable" scrollButtons="auto" allowScrollButtonsMobile sx={{ mt: 2, borderBottom: 1, borderColor: 'divider' }}>
        <Tab label="Informação" />
        <Tab label="Financeiro" />
        <Tab label="Referência" />
        <Tab label="Bem e imóvel" />
        {/* OP-CL2-04: "5 Pessoal" (parentes) só para física, "5 Sócio" só para jurídica */}
        <Tab label={fisica ? 'Pessoal' : 'Sócio'} />
        <Tab label="Profissional" />
        {/* OP-CF-04 / CL3-D4: só com o cliente gravado */}
        <Tab label="Filial" disabled={!cliente.existe} />
        <Tab label="Complemento" />
      </Tabs>

      <Box sx={{ pt: 2 }}>
        {aba === 0 && (
          <Grid container spacing={2}>
            {lookup('idAreaVenda', 'areaVenda', 'Área de venda', 4)}
            {lookup('idRotaVenda', 'rota', 'Rota de venda', 4, { aoTrocar: (v) => trocarRota('idRotaVenda', v) })}
            {lookup('idRotaEntrega', 'rota', 'Rota de entrega', 4)}
            {lookup('idComissionado', 'comissionado', 'Comissionado padrão', 4)}
            {mostraProjeto(cliente) && lookup('idProjetos', 'projeto', 'Projeto', 4)}
            {lookup('idCondicaoPagamento', 'condicaoPagamento', 'Condição de pagamento preferencial', 4, { buscar: buscaCondicaoCliente })}
            {lookup('idMeioPublicidade', 'meioPublicidade', 'Meio de publicidade', 4)}
            {enumerado('idTipoFrete', 'Tipo frete', frete, 4)}
            {marca('enviarCNDNFe', 'Enviar CND Estadual NF-e')}
            {marca('obrigatorioReceberPedidoCompraB2B', 'Obrigatório informar pedido compra (B2B)')}
          </Grid>
        )}

        {aba === 1 && (
          <Grid container spacing={2}>
            {lookup('idPortador', 'portador', 'Portador padrão', 4)}
            {lookup('idRotaCobranca', 'rota', 'Rota cobrança', 4, { aoTrocar: (v) => trocarRota('idRotaCobranca', v) })}
            {enumerado('idDiaSemanaCobranca', 'Dia cobrança', dias, 2)}
            {texto('horaCobranca', 'Hora', 2, { type: 'time', slotProps: { inputLabel: { shrink: true } } })}
            {marca('itemFinanceiroPadrao', 'Aplicar o item financeiro padrão?')}
            {enumerado('idImovel', 'Imóvel', imoveis, 4)}
            {numero('valorAluguel', 'Valor locação', 4)}
            {texto('tipoOutraReceita', 'Descritivo de outras rendas', 4, { slotProps: { htmlInput: { maxLength: 30 } } })}
            {numero('valorOutraReceita', 'Valor (outras rendas)', 4)}
            <Grid size={{ xs: 12 }}><CartoesGrade isBrowse={isBrowse} /></Grid>
          </Grid>
        )}

        {aba === 2 && <ReferenciasGrade isBrowse={isBrowse} />}
        {aba === 3 && <BensGrade isBrowse={isBrowse} />}
        {aba === 4 && (fisica ? <ParentesGrade isBrowse={isBrowse} /> : <SociosGrade isBrowse={isBrowse} />)}

        {aba === 5 && (
          <Grid container spacing={2}>
            {texto('localTrabalho', 'Empresa de trabalho', 6, { slotProps: { htmlInput: { maxLength: 50 } } })}
            {texto('telefoneTrabalho', 'Telefone de trabalho', 3, { slotProps: { htmlInput: { maxLength: 11 } } })}
            {texto('profissao', 'Profissão', 3, { slotProps: { htmlInput: { maxLength: 30 } } })}
            {texto('dataAdmissao', 'Data de admissão', 3, { type: 'date', slotProps: { inputLabel: { shrink: true } } })}
            {numero('rendaMensal', 'Renda mensal', 3)}
          </Grid>
        )}

        {aba === 6 && (cliente.existe
          ? <FiliaisGrade isBrowse={isBrowse} />
          : <Alert severity="info">As filiais aparecem depois que o cliente for gravado.</Alert>)}

        {aba === 7 && (mostraComplemento(cliente) ? (
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Usuário inclusão" value={cliente.idUsuarioInclusao ?? ''} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Data inclusão" value={data(cliente.dataInclusao)} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Hora inclusão" value={hora(cliente.horaInclusao)} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Usuário alteração" value={cliente.idUsuarioAlteracao ?? ''} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Data alteração" value={data(cliente.dataAlteracao)} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Hora alteração" value={hora(cliente.horaAlteracao)} /></Grid>
          </Grid>
        ) : (
          <Alert severity="info">A auditoria aparece depois que o cliente for gravado.</Alert>
        ))}
      </Box>
    </Box>
  );
};
