// Dados gerais da física e da jurídica — docs/spec_entidade_dados_gerais.md v1.1 (RV-39a).
import React from 'react';
import {
  Box,
  Grid,
  TextField,
  FormControl,
  InputLabel,
  Select,
  MenuItem,
  Checkbox,
  FormControlLabel,
  Card,
  Typography,
  FormHelperText,
} from '@mui/material';
import { useFormContext, Controller } from 'react-hook-form';
import type { IEntidadeForm, ITabProps } from '../types';
import { CPFMask, CNPJMask } from '../../../../components/common/TextMasks';
import { Lookup } from '../../../../components/common/Lookup/Lookup';
import type { TipoLookup } from '../../../../components/common/Lookup/catalogo';
import { useParametroBool } from '../../../../hooks/useParametro';
import { deveLimparCpfCnpj } from '../cpfCnpj';
import {
  OPCOES_SEXO,
  OPCOES_ESTADO_CIVIL,
  OPCOES_REGIME,
  OPCOES_ENQUADRAMENTO,
  OPCOES_CONTRIBUINTE,
  aoTrocarJuridica,
  inscricaoAoTrocarContribuinte,
  type IOpcao,
} from '../dadosGerais';

type CampoCodigo = 'sexo' | 'estadoCivil' | 'contribuinteIcms' | 'regimeTributario' | 'enquadramento';
type CampoLookup = 'idCidadeNascimento' | 'idGrauInstrucao' | 'naturezaJuridica';
type CampoTexto =
  | 'rg' | 'rgEmissor' | 'rgEmissao' | 'dataNascimento' | 'inscricaoEstadual' | 'inscricaoMunicipal' | 'inscricaoSuframa'
  | 'emailPrincipal' | 'emailCompras' | 'emailFinanceiro' | 'emailVendas' | 'emailNfe' | 'homePage' | 'observacao';

export const DadosGeraisTab: React.FC<ITabProps> = ({ isBrowse }) => {
  const { register, control, watch, setValue, getValues, formState: { errors } } = useFormContext<IEntidadeForm>();
  // Legado VerificaEntidade.EmitirMsgCpfCnpjInvalido: pergunta ao sair do campo só se o parâmetro aceita inválido.
  const aceitaCpfCnpjInvalido = useParametroBool('ACEITACNPJCPFINVALIDO');
  const conferirCpfCnpj = (campo: 'cpf' | 'cnpj', valor: string) => {
    if (deveLimparCpfCnpj(valor, aceitaCpfCnpjInvalido, (p) => window.confirm(p))) setValue(campo, '');
  };

  const tipoPessoa = watch('tipoPessoa');
  const fisicaTipoJuridica = watch('fisicaTipoJuridica');

  const texto = (campo: CampoTexto, label: string, sm: number, extra: Record<string, unknown> = {}) => (
    <Grid size={{ xs: 12, sm }}>
      <TextField
        {...register(campo)}
        fullWidth
        label={label}
        disabled={isBrowse}
        error={!!errors[campo]}
        helperText={errors[campo]?.message as string | undefined}
        {...extra}
      />
    </Grid>
  );
  const data = (campo: 'rgEmissao' | 'dataNascimento', label: string) =>
    texto(campo, label, 2, { type: 'date', slotProps: { inputLabel: { shrink: true } } });

  // DG-D2: listas com os códigos do legado; vazio = não informado (grava 0).
  const codigo = (campo: CampoCodigo, label: string, opcoes: IOpcao[], sm: number, opts: { required?: boolean; aoTrocar?: (v: number | null) => void } = {}) => (
    <Grid size={{ xs: 12, sm }}>
      <Controller
        name={campo}
        control={control}
        render={({ field }) => (
          <FormControl fullWidth required={opts.required} disabled={isBrowse} error={!!errors[campo]}>
            <InputLabel>{label}</InputLabel>
            <Select
              value={field.value ?? ''}
              label={label}
              onChange={(e) => {
                const bruto = e.target.value as unknown as number | '';
                const v = bruto === '' ? null : Number(bruto);
                field.onChange(v);
                opts.aoTrocar?.(v);
              }}
              onBlur={field.onBlur}
            >
              {!opts.required && <MenuItem value=""><em>Não informado</em></MenuItem>}
              {opcoes.map((o) => (
                <MenuItem key={o.codigo} value={o.codigo}>{o.descricao}</MenuItem>
              ))}
            </Select>
            {errors[campo] && <FormHelperText>{errors[campo]?.message as string}</FormHelperText>}
          </FormControl>
        )}
      />
    </Grid>
  );

  const lookup = (campo: CampoLookup, tipo: TipoLookup, label: string, sm: number) => (
    <Grid size={{ xs: 12, sm }}>
      <Controller
        name={campo}
        control={control}
        render={({ field }) => (
          <Lookup
            tipo={tipo}
            label={label}
            value={field.value ?? null}
            onChange={(id) => field.onChange(id)}
            disabled={isBrowse}
            error={!!errors[campo]}
            helperText={errors[campo]?.message as string | undefined}
          />
        )}
      />
    </Grid>
  );

  // OP-DG-02: Isento põe "ISENTO" na inscrição estadual.
  const aoTrocarContribuinte = (v: number | null) =>
    setValue('inscricaoEstadual', inscricaoAoTrocarContribuinte(v, getValues('inscricaoEstadual') ?? ''), { shouldDirty: true });

  // Dados da jurídica: inscrições, contribuinte, regime, enquadramento e natureza jurídica.
  const fiscais = (
    <>
      {texto('inscricaoEstadual', 'Inscrição Estadual', 3)}
      {texto('inscricaoMunicipal', 'Inscrição Municipal', 3)}
      {texto('inscricaoSuframa', 'Inscrição SUFRAMA', 3)}
      {codigo('contribuinteIcms', 'Contribuinte ICMS', OPCOES_CONTRIBUINTE, 3, { required: true, aoTrocar: aoTrocarContribuinte })}
      {codigo('regimeTributario', 'Regime Tributário', OPCOES_REGIME, 4)}
      {codigo('enquadramento', 'Enquadramento', OPCOES_ENQUADRAMENTO, 3)}
      {lookup('naturezaJuridica', 'naturezaJuridica', 'Natureza Jurídica', 5)}
    </>
  );

  return (
    <Box>
      {tipoPessoa === 2 ? (
        <Box>
          <Grid container spacing={3}>
            <Grid size={{ xs: 12, sm: 3 }}>
              <Controller
                name="cpf"
                control={control}
                render={({ field, fieldState: { error } }) => (
                  <TextField
                    {...field}
                    onBlur={() => { field.onBlur(); conferirCpfCnpj('cpf', String(field.value ?? '')); }}
                    fullWidth
                    label="CPF"
                    disabled={isBrowse}
                    error={!!error}
                    helperText={error?.message}
                    slotProps={{ input: { inputComponent: CPFMask as any } }}
                  />
                )}
              />
            </Grid>
            {texto('rg', 'RG', 3)}
            {texto('rgEmissor', 'Órgão emissor', 2)}
            {data('rgEmissao', 'Emissão RG')}
            {data('dataNascimento', 'Nascimento')}

            {codigo('sexo', 'Sexo', OPCOES_SEXO, 3)}
            {codigo('estadoCivil', 'Estado Civil', OPCOES_ESTADO_CIVIL, 3)}
            {lookup('idCidadeNascimento', 'cidade', 'Cidade de Nascimento', 3)}
            {lookup('idGrauInstrucao', 'grauInstrucao', 'Grau de Instrução', 3)}

            <Grid size={{ xs: 12 }}>
              <Controller
                name="fisicaTipoJuridica"
                control={control}
                render={({ field: { value, onChange, ...rest } }) => (
                  <FormControlLabel
                    control={
                      <Checkbox
                        checked={!!value}
                        disabled={isBrowse}
                        onChange={(e) => {
                          onChange(e.target.checked);
                          // OP-DG-04 (LimparEdicaoPessoa).
                          for (const [campo, valor] of Object.entries(aoTrocarJuridica(e.target.checked, getValues('razaoSocial')))) {
                            setValue(campo as keyof IEntidadeForm, valor as never, { shouldDirty: true });
                          }
                        }}
                        {...rest}
                      />
                    }
                    label="Pessoa física com característica jurídica"
                  />
                )}
              />
            </Grid>
          </Grid>

          {fisicaTipoJuridica && (
            <Card variant="outlined" sx={{ mt: 3, p: 3 }}>
              <Typography variant="subtitle2" sx={{ mb: 2, fontWeight: 700 }}>
                Dados de pessoa jurídica (física com característica jurídica)
              </Typography>
              <Grid container spacing={2}>{fiscais}</Grid>
            </Card>
          )}
        </Box>
      ) : (
        <Grid container spacing={3}>
          <Grid size={{ xs: 12, sm: 3 }}>
            <Controller
              name="cnpj"
              control={control}
              render={({ field, fieldState: { error } }) => (
                <TextField
                  {...field}
                  onBlur={() => { field.onBlur(); conferirCpfCnpj('cnpj', String(field.value ?? '')); }}
                  fullWidth
                  label="CNPJ"
                  disabled={isBrowse}
                  error={!!error}
                  helperText={error?.message}
                  slotProps={{ input: { inputComponent: CNPJMask as any } }}
                />
              )}
            />
          </Grid>
          {fiscais}
        </Grid>
      )}

      {/* Aba E-mail e campo Observação do legado (VAL-DG-07). */}
      <Card variant="outlined" sx={{ mt: 3, p: 3 }}>
        <Typography variant="subtitle2" sx={{ mb: 2, fontWeight: 700 }}>E-mail e observação</Typography>
        <Grid container spacing={2}>
          {texto('emailPrincipal', 'E-mail', 4)}
          {texto('emailCompras', 'E-mail compras', 4)}
          {texto('emailFinanceiro', 'E-mail financeiro', 4)}
          {texto('emailVendas', 'E-mail vendas', 4)}
          {texto('emailNfe', 'E-mail NF-e', 4)}
          {texto('homePage', 'Home page', 4)}
          <Grid size={{ xs: 12 }}>
            <Controller
              name="anexarBoleto"
              control={control}
              render={({ field: { value, onChange, ...rest } }) => (
                <FormControlLabel
                  control={<Checkbox checked={!!value} disabled={isBrowse} onChange={(e) => onChange(e.target.checked)} {...rest} />}
                  label="Anexar boleto no e-mail da NF-e"
                />
              )}
            />
          </Grid>
          {texto('observacao', 'Observação', 12, { multiline: true, minRows: 3 })}
        </Grid>
      </Card>
    </Box>
  );
};
