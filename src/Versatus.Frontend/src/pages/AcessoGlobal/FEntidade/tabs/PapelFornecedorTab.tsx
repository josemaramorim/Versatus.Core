// Papel Fornecedor, parte 1 — docs/spec_entidade_fornecedor_parte1.md v1.0 (FN-D1): os campos e as sub-abas
// 1 Representante, 2 Contas e 3 Complemento. Os dados ficam em `fornecedor` e vão com a Entidade ao salvar (FN-D2).
import React, { useEffect, useState } from 'react';
import { Alert, Box, Checkbox, CircularProgress, FormControlLabel, Grid, Tab, Tabs, TextField, Typography } from '@mui/material';
import { Controller, useFormContext } from 'react-hook-form';
import type { IEntidadeForm } from '../types';
import { Lookup } from '../../../../components/common/Lookup/Lookup';
import { buildApiEndpoint, getApiHeaders } from '../../../../config/api';
import {
  TAMANHO, contaVazia, fornecedorDoBackend, mostraComplementoFornecedor, validarConta, validarRepresentante,
  type IFornecedorConta, type IFornecedorRepresentante,
} from '../fornecedor';
import { Dialogo, ListaGrade, type PropsDialogo } from './ClienteListasGrades';

/** Diálogo da sub-aba 1 Representante (uma coluna, "Representante"; Lookup representante, Regra 20). */
const RepresentanteDialogo: React.FC<PropsDialogo<IFornecedorRepresentante> & { idEntidade: number }> = ({
  inicial, outros, onConfirmar, onCancelar, idEntidade,
}) => {
  const [r, setR] = useState(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const confirmar = () => {
    const e = validarRepresentante(r, inicial, outros, idEntidade);
    setErros(e);
    if (e.length === 0) onConfirmar(r);
  };
  return (
    <Dialogo titulo="Representante" erros={erros} onConfirmar={confirmar} onCancelar={onCancelar}>
      <Grid size={12}>
        <Lookup tipo="representante" label="Representante" required value={r.idRepresentante} disabled={inicial.gravado}
          onChange={(id, item) => setR({ ...r, idRepresentante: (id as number | null) ?? null, nome: item?.descricao ?? '' })} />
      </Grid>
    </Dialogo>
  );
};

/** Diálogo da sub-aba 2 Contas. O banco não tem cadastro: Lookup `banco` sem Info (PX-12, FN-D5). */
const ContaDialogo: React.FC<PropsDialogo<IFornecedorConta>> = ({ inicial, onConfirmar, onCancelar }) => {
  const [c, setC] = useState(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const confirmar = () => {
    const e = validarConta(c);
    setErros(e);
    if (e.length === 0) onConfirmar(c);
  };
  const texto = (campo: keyof typeof TAMANHO & keyof IFornecedorConta, label: string, sm: number, required = false) => (
    <Grid size={{ xs: 12, sm }}>
      <TextField label={label} size="small" fullWidth required={required} value={c[campo] as string}
        slotProps={{ htmlInput: { maxLength: TAMANHO[campo] } }} onChange={(e) => setC({ ...c, [campo]: e.target.value })} />
    </Grid>
  );
  return (
    <Dialogo titulo="Conta" erros={erros} onConfirmar={confirmar} onCancelar={onCancelar}>
      <Grid size={12}>
        <Lookup tipo="banco" label="Banco" required value={c.idBanco}
          onChange={(id, item) => setC({ ...c, idBanco: (id as number | null) ?? null, descricaoBanco: item?.descricao ?? '' })} />
      </Grid>
      {texto('agencia', 'Agência', 3, true)}
      {texto('digitoAgencia', 'Dígito ag.', 2, true)}
      {texto('contaCorrente', 'Conta', 4, true)}
      {texto('digitoConta', 'Dígito conta', 3, true)}
      {texto('tipoConta', 'Tipo conta', 4)}
      {texto('favorecido', 'Favorecido', 8)}
      {texto('cpfCnpjFavorecido', 'CPF/CNPJ fav.', 4)}
      {texto('complemento', 'Complemento', 8)}
    </Dialogo>
  );
};

export const PapelFornecedorTab: React.FC<{ isBrowse: boolean; idEntidade: number }> = ({ isBrowse, idEntidade }) => {
  const { control, watch, getValues, setValue } = useFormContext<IEntidadeForm>();
  const fornecedor = watch('fornecedor');
  const [erro, setErro] = useState<string | null>(null);
  const [subAba, setSubAba] = useState(0);

  // Carregado uma vez por entidade; setValue (não resetField), como nas abas Cliente e Representante.
  useEffect(() => {
    if (getValues('fornecedor')) return;
    let ativo = true;
    fetch(buildApiEndpoint(`/api/Entidade/${idEntidade || 0}/fornecedor`), { headers: getApiHeaders() })
      .then(async (r) => {
        if (!r.ok) throw new Error();
        const dados = fornecedorDoBackend(await r.json());
        if (ativo) setValue('fornecedor', dados, { shouldDirty: false });
      })
      .catch(() => ativo && setErro('Não foi possível carregar os dados do fornecedor.'));
    return () => {
      ativo = false;
    };
  }, [idEntidade, getValues, setValue]);

  if (erro) return <Box sx={{ p: 2 }}><Alert severity="error">{erro}</Alert></Box>;
  if (!fornecedor) return <Box sx={{ p: 3, textAlign: 'center' }}><CircularProgress size={28} /></Box>;

  const complemento = mostraComplementoFornecedor(fornecedor);
  const aba = !complemento && subAba === 2 ? 0 : subAba;
  const data = (v: string | null) => (v ? new Date(v).toLocaleDateString('pt-BR') : '');
  const hora = (v: string | null) => (v ? new Date(v).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }) : '');
  // OP-FN-04: o favorecido padrão é a própria entidade.
  const nomeEntidade = () => String(getValues('razaoSocial') ?? '');
  const cpfCnpjEntidade = () => String((Number(getValues('tipoPessoa')) === 3 ? getValues('cnpj') : getValues('cpf')) ?? '');
  const lookup = (name: 'fornecedor.idCategoria' | 'fornecedor.idCondicaoPagamento', tipo: 'categoria' | 'condicaoPagamento', label: string) => (
    <Controller name={name} control={control}
      render={({ field }) => (
        <Lookup tipo={tipo} label={label} value={field.value ?? null} disabled={isBrowse} onChange={(id) => field.onChange(id ?? null)} />
      )} />
  );

  return (
    <Box sx={{ p: 2 }}>
      <Grid container spacing={2} sx={{ alignItems: 'center' }}>
        <Grid size={{ xs: 12, sm: 6 }}>{lookup('fornecedor.idCategoria', 'categoria', 'Categoria')}</Grid>
        <Grid size={{ xs: 12, sm: 6 }}>{lookup('fornecedor.idCondicaoPagamento', 'condicaoPagamento', 'Condição pagamento')}</Grid>
        <Grid size={{ xs: 12, sm: 4 }}>
          <Controller name="fornecedor.codigoAlternativo" control={control}
            render={({ field }) => (
              <TextField label="Nº alternativo" size="small" fullWidth disabled={isBrowse} value={field.value ?? ''}
                slotProps={{ htmlInput: { maxLength: TAMANHO.codigoAlternativo } }} onChange={(e) => field.onChange(e.target.value)} />
            )} />
        </Grid>
        <Grid size={{ xs: 12, sm: 4 }}>
          <Controller name="fornecedor.fornecedorCotacao" control={control}
            render={({ field }) => (
              <FormControlLabel label="Fornecedor de cotação" disabled={isBrowse}
                control={<Checkbox checked={!!field.value} onChange={(e) => field.onChange(e.target.checked)} />} />
            )} />
        </Grid>
        <Grid size={{ xs: 12, sm: 4 }}>
          <Controller name="fornecedor.ativo" control={control}
            render={({ field }) => (
              <FormControlLabel label="Ativo" disabled={isBrowse}
                control={<Checkbox checked={!!field.value} onChange={(e) => field.onChange(e.target.checked)} />} />
            )} />
        </Grid>
      </Grid>

      <Tabs value={aba} onChange={(_, v) => setSubAba(v)} variant="scrollable" allowScrollButtonsMobile sx={{ mt: 2, mb: 1 }}>
        <Tab label="1 Representante" />
        <Tab label="2 Contas" />
        {complemento && <Tab label="3 Complemento" />}
      </Tabs>

      {aba === 0 && (
        <ListaGrade<IFornecedorRepresentante> caminho="fornecedor.representantes" titulo="Representantes" item="representante"
          isBrowse={isBrowse} vazio={() => ({ idRepresentante: null, nome: '', gravado: false })}
          Editor={(p) => <RepresentanteDialogo {...p} idEntidade={idEntidade} />}
          colunas={[
            { titulo: 'Representante', valor: (r) => r.idRepresentante ?? '' },
            { titulo: 'Nome', valor: (r) => r.nome },
          ]} />
      )}
      {aba === 1 && (
        <ListaGrade<IFornecedorConta> caminho="fornecedor.contas" titulo="Contas" item="conta" isBrowse={isBrowse}
          vazio={() => contaVazia(nomeEntidade(), cpfCnpjEntidade())} Editor={ContaDialogo}
          colunas={[
            { titulo: 'Banco', valor: (c) => (c.idBanco ? `${c.idBanco} - ${c.descricaoBanco}` : '') },
            { titulo: 'Agência', valor: (c) => c.agencia },
            { titulo: 'Dígito ag.', valor: (c) => c.digitoAgencia },
            { titulo: 'Conta', valor: (c) => c.contaCorrente },
            { titulo: 'Dígito conta', valor: (c) => c.digitoConta },
            { titulo: 'Tipo conta', valor: (c) => c.tipoConta },
            { titulo: 'Favorecido', valor: (c) => c.favorecido },
            { titulo: 'CPF/CNPJ fav.', valor: (c) => c.cpfCnpjFavorecido },
            { titulo: 'Complemento', valor: (c) => c.complemento },
          ]} />
      )}
      {aba === 2 && complemento && (
        <Box>
          <Typography variant="subtitle2" sx={{ mb: 1 }}>Usuário</Typography>
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Usuário inclusão" value={fornecedor.usuarioInclusao ?? ''} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Data inclusão" value={data(fornecedor.dataInclusao)} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Hora inclusão" value={hora(fornecedor.horaInclusao)} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Usuário alteração" value={fornecedor.usuarioAlteracao ?? ''} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Data alteração" value={data(fornecedor.dataAlteracao)} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Hora alteração" value={hora(fornecedor.horaAlteracao)} /></Grid>
          </Grid>
        </Box>
      )}
    </Box>
  );
};
