import React, { useState, useEffect } from 'react';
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
  Tabs, 
  Tab, 
  Typography,
  Snackbar,
  Alert,
  FormHelperText,
  Switch
} from '@mui/material';
import { useForm, FormProvider, Controller } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useEnumOptions } from '../../../hooks/useEnums';
import { useTabs, useCurrentTabId } from '../../../context/TabsContext';

import { CadastroBasePage } from '../../../components/crud/CadastroBasePage';
import { EntidadeCadastroConfig } from './EntidadeCadastroConfig';
import type { CadastroModalMode } from '../../../types/cadastro';

import type { IEntidadeForm } from './types';
import { entidadeSchema } from './schema';

import { DadosGeraisTab } from './tabs/DadosGeraisTab';
import { InfoGeraisTab } from './tabs/InfoGeraisTab';
import { PapelEmMigracao } from './tabs/PapelEmMigracao';
import { PapelClienteTab } from './tabs/PapelClienteTab';
import { PapelRepresentanteTab } from './tabs/PapelRepresentanteTab';
import { PapelAgenciaTab, PapelCategoriaTab, PapelContadorTab, PapelIntermediadorTab } from './tabs/PapeisSimplesTabs';
import { PapelFornecedorTab } from './tabs/PapelFornecedorTab';
import { useParametro } from '../../../hooks/useParametro';
import { tipoPessoaPadrao, ehClienteConsumidor, MSG_CLIENTE_CONSUMIDOR } from './parametrosEntidade';
import {
  aoTrocarJuridica, aoTrocarTipoPessoa, contribuintePadrao, marcaCaracteristica, rotaTipoEspecifico, tipoEspecificoPadrao,
} from './dadosGerais';
import { Lookup } from '../../../components/common/Lookup/Lookup';
import { buildApiEndpoint, getApiHeaders } from '../../../config/api';

export interface IEntidadeFormViewProps {
  mode: CadastroModalMode;
  record: IEntidadeForm;
  onSave: (data: IEntidadeForm) => void;
}


/** Rótulo de cada papel, igual ao da aba (renderRoleTabs). */
/** Papéis com aba própria; os outros mostram o aviso "em migração". */
const PAPEIS_MIGRADOS = ['cliente', 'representante', 'fornecedor', 'prospecto', 'outro', 'contador', 'intermediador', 'agencia'];

const NOME_PAPEL: Record<string, string> = {
  cliente: 'Cliente', fornecedor: 'Fornecedor', funcionario: 'Funcionário', transportadora: 'Transportadora',
  filial: 'Filial', representante: 'Representante', contador: 'Contador', comissionado: 'Comissionado',
  agencia: 'Agência', financeira: 'Inst. Financeira', obra: 'Obra', outro: 'Outro', prospecto: 'Prospecto',
  aluno: 'Aluno', professor: 'Professor', intermediador: 'Intermediador',
};

export const EntidadeFormView: React.FC<IEntidadeFormViewProps> = ({
  mode,
  record,
  onSave
}) => {
  const { options: fetchedOptions } = useEnumOptions(1); // 1 = EntidadeFisicaJuridica
  const tipoPessoaOptions = fetchedOptions && fetchedOptions.length > 0
    ? fetchedOptions
    : [
        { value: 2, label: 'Física' },
        { value: 3, label: 'Jurídica' }
      ];

  const [toast, setToast] = useState<{
    open: boolean;
    message: string;
    severity: 'success' | 'error';
  }>({
    open: false,
    message: '',
    severity: 'success',
  });

  const showMessage = (message: string, severity: 'success' | 'error' = 'success') => {
    setToast({
      open: true,
      message,
      severity,
    });
  };

  const [activeMainTab, setActiveMainTab] = useState(0);
  const [activeInfoTab, setActiveInfoTab] = useState(0);

  // EP-04: o cliente consumidor (parâmetro) abre só para consulta.
  const clienteConsumidor = useParametro('ClienteConsumidor');
  const bloqueadoConsumidor = mode === 'edit' && ehClienteConsumidor(clienteConsumidor, record?.codigo);
  const isBrowse = mode === 'delete' || mode === 'view' || bloqueadoConsumidor;
  // EP-03: o Novo abre com o tipo de pessoa do parâmetro.
  const parametroTipoPessoa = useParametro('TipoPessoaPadraoEntidade');
  // OP-TE-01: tipo específico padrão da física (PAR-48) e da jurídica (PAR-49).
  const parTipoEspecificoFisica = useParametro('TipoEspecificoEntidadeFisica');
  const parTipoEspecificoJuridica = useParametro('TipoEspecificoEntidadeJuridica');

  const { marcarDirty } = useTabs();
  const tabId = useCurrentTabId();

  // Configuração do React Hook Form
  const methods = useForm<IEntidadeForm>({
    resolver: zodResolver(entidadeSchema) as any,
    defaultValues: record,
    mode: 'onChange',
  });

  const { handleSubmit, reset, control, formState: { errors, isDirty }, watch, setValue, getValues } = methods;

  // Sincronizar record do CRUD com o Form State
  useEffect(() => {
    if (mode === 'insert') {
      const tipo = tipoPessoaPadrao(parametroTipoPessoa);
      reset({
        ...record, tipoPessoa: tipo, contribuinteIcms: contribuintePadrao(tipo, false), // OP-DG-01
        idTipoEspecificoEntidade: tipoEspecificoPadrao(tipo, parTipoEspecificoFisica, parTipoEspecificoJuridica), // OP-TE-01
      });
    } else {
      reset(record);
    }
  }, [record, reset, mode, parametroTipoPessoa, parTipoEspecificoFisica, parTipoEspecificoJuridica]);

  /** OP-TE-02: tipo de física com "Auto marcar física/jurídica" marca a característica de jurídica. */
  const aoEscolherTipoEspecifico = async (id: number | null) => {
    if (!id || getValues('tipoPessoa') !== 2 || getValues('fisicaTipoJuridica')) return;
    const r = await fetch(buildApiEndpoint(`/api/TipoEspecificoEntidade/${id}`), { headers: getApiHeaders() }).catch(() => null);
    const tipo = r?.ok ? await r.json() : null;
    if (!marcaCaracteristica(tipo, 2)) return;
    setValue('fisicaTipoJuridica', true, { shouldDirty: true });
    for (const [campo, valor] of Object.entries(aoTrocarJuridica(true, getValues('razaoSocial')))) {
      setValue(campo as keyof IEntidadeForm, valor as never, { shouldDirty: true });
    }
  };

  // Sincronizar estado de formulário alterado (dirty) com a aba proprietária
  useEffect(() => {
    if (tabId && mode !== 'view' && mode !== 'delete') {
      marcarDirty(tabId, isDirty);
    }
  }, [isDirty, tabId, mode, marcarDirty]);

  // Observar mudanças em tempo real para campos que controlam abas e seções condicionais
  const watchedValues = watch([
    'tipoPessoa',
    'isCliente',
    'isFornecedor',
    'isFuncionario',
    'isTransportadora',
    'isComissionado',
    'isFilial',
    'isAgencia',
    'isFinanceira',
    'isObra',
    'isRepresentante',
    'isOutro',
    'isProspecto',
    'isContador',
    'isAluno',
    'isProfessor',
    'isIntermediador',
  ]);

  const [
    tipoPessoa,
    isCliente,
    isFornecedor,
    isFuncionario,
    isTransportadora,
    isComissionado,
    isFilial,
    isAgencia,
    isFinanceira,
    isObra,
    isRepresentante,
    isOutro,
    isProspecto,
    isContador,
    isAluno,
    isProfessor,
    isIntermediador,
  ] = watchedValues;

  const currentRecord = {
    tipoPessoa,
    isCliente,
    isFornecedor,
    isFuncionario,
    isTransportadora,
    isComissionado,
    isFilial,
    isAgencia,
    isFinanceira,
    isObra,
    isRepresentante,
    isOutro,
    isProspecto,
    isContador,
    isAluno,
    isProfessor,
    isIntermediador,
  };

  // Detectar quantidade de erros de validação por aba
  const getTabErrorCount = (tabName: string) => {
    const errorKeys = Object.keys(errors);
    if (errorKeys.length === 0) return 0;

    let fields: string[] = [];
    switch (tabName) {
      case 'dados_gerais':
        fields = [
          'razaoSocial', 'apelido', 'tipoPessoa', 'idTipoEspecificoEntidade',
          'cpf', 'rg', 'rgEmissor', 'rgEmissao', 'dataNascimento', 'sexo',
          'estadoCivil', 'idCidadeNascimento', 'idGrauInstrucao', 'fisicaTipoJuridica',
          'inscricaoEstadual', 'inscricaoMunicipal', 'inscricaoSuframa',
          'contribuinteIcms', 'cnpj', 'regimeTributario', 'naturezaJuridica', 'enquadramento',
          'emailPrincipal', 'emailVendas', 'emailCompras', 'emailFinanceiro', 'emailNfe', 'homePage', 'observacao'
        ];
        break;
      case 'info_gerais':
        fields = [
          'enderecos', 'telefones', 'contatos', 'cnaes', 'empresas'
        ];
        break;
      case 'cliente':
        fields = [
          'cliente'
        ];
        break;
      case 'fornecedor':
        fields = ['fornecedor'];
        break;
      case 'funcionario':
        fields = [
          'funcionarioMatricula', 'funcionarioCargo', 'funcionarioSalario',
          'funcionarioTipoSalario', 'funcionarioCargaHoraria', 'funcionarioDepartamento',
          'funcionarioHorario', 'dataAdmissao', 'dataDemissao', 'funcionarioSituacao',
          'funcionarioCaged', 'funcionarioNomePai', 'funcionarioNomeMae', 'cnhNumero',
          'cnhCategoria', 'cnhVencimento', 'ctpsNumero', 'ctpsSerie', 'ctpsUf',
          'ctpsEmissao', 'pisNumero', 'pisBanco', 'fuAgenciaPis', 'fuNomeAgenciaPis',
          'pisInscricao', 'fgtsBanco', 'fgtsAgencia', 'fuNomeAgenciaFgts', 'fgtsConta',
          'fuCategoriaFgts', 'fuDataFgts', 'fuFgtsOpcao', 'fuBancoConta', 'fuAgenciaConta',
          'fuAgenciaDigito', 'fuContaSalario', 'fuContaDigito', 'fuTipoConta', 'fuRaisRaca',
          'fuRaisVinculo', 'fuRaisTipoAdmissao', 'fuRaisTipoDeficiencia', 'funcDependentes'
        ];
        break;
      case 'transportadora':
        fields = [
          'idCategoriaTransportadora', 'rntrc', 'tipoProprietario', 'tipoTransportador',
          'tipoFretePadrao', 'tAtivo', 'transpVeiculos'
        ];
        break;
      case 'filial':
        fields = [
          'filialCodigoEmpresa', 'filialRegimeIss', 'filialCnaeServicoFiscal',
          'filialContador', 'filialSpedPerfil', 'filialIndicadorAtividade',
          'filialClassificacaoIndustrial', 'filialCarteiraDigital', 'filialCodigoServicoFiscal',
          'flAtivo', 'filialIncentivoFiscal', 'filialUsaSituacaoTributariaFornecedor',
          'filialEnviarInventarioSt', 'filialCodigoAtividadeCp', 'filialCodigoReceitaCp',
          'filialTipoEmitenteMdfe', 'filialAutorizadosXml'
        ];
        break;
      case 'obra':
        fields = [
          'obraIdCliente', 'obraResponsavel', 'oDataInicio', 'oPrevisaoInicio',
          'oPrevisaoFim', 'oDataFim', 'obraSituacao', 'oDataSituacao',
          'obraTabelaPreco', 'obraCategoria', 'oAtivo', 'oReservaEstoque',
          'obraIdCentroCusto', 'obraIdProjeto', 'obraIdOperacaoAtendimento',
          'obraIdOperacaoDevolucao'
        ];
        break;
      case 'contador':
        fields = ['contador'];
        break;
      case 'representante':
        fields = ['representante'];
        break;
      case 'comissionado':
        fields = ['comissaoNomeComercial', 'comissaoPercentual', 'comissaoTipo', 'tipoComissionado', 'idCategoriaComissionado', 'idUsuarioVinculado', 'cmAtivo'];
        break;
      case 'agencia':
        fields = ['agencia'];
        break;
      case 'financeira':
        fields = ['financeiraNomeResumido', 'idCategoriaFinanceira', 'financeiraContaCorrente', 'financeiraTaxaExtra', 'financeiraDiaVencimento', 'fnAtivo'];
        break;
      case 'outro':
        fields = ['outro'];
        break;
      case 'prospecto':
        fields = ['prospecto'];
        break;
      case 'aluno':
        fields = ['alTipoResponsavel', 'alIdClienteResponsavel', 'alDiaPreferenicaPagamento', 'alDataCadastro', 'alAtivo'];
        break;
      case 'professor':
        fields = ['pfDataCadastro', 'pfAtivo', 'filiaisVinculadas'];
        break;
      case 'intermediador':
        fields = ['intermediador'];
        break;
    }

    return errorKeys.filter(key => fields.includes(key)).length;
  };

  // Renderizar rótulo da aba com indicador de erros
  const renderTabLabel = (label: string, tabName: string) => {
    const errorCount = getTabErrorCount(tabName);
    return (
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
        <Typography variant="body2" sx={{ fontWeight: errorCount > 0 ? 600 : 400 }}>{label}</Typography>
        {errorCount > 0 && (
          <Box
            sx={{
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              bgcolor: 'error.main',
              color: 'error.contrastText',
              borderRadius: '50%',
              width: 16,
              height: 16,
              fontSize: '0.65rem',
              fontWeight: 'bold',
            }}
          >
            {errorCount}
          </Box>
        )}
      </Box>
    );
  };

  // Dinamizar cabeçalho de abas corporativas
  const renderRoleTabs = () => {
    const roleTabs: React.ReactNode[] = [];
    if (currentRecord.isCliente) roleTabs.push(<Tab label={renderTabLabel("Cliente", "cliente")} key="isCliente" />);
    if (currentRecord.isFornecedor) roleTabs.push(<Tab label={renderTabLabel("Fornecedor", "fornecedor")} key="isFornecedor" />);
    if (currentRecord.isFuncionario) roleTabs.push(<Tab label={renderTabLabel("Funcionário", "funcionario")} key="isFuncionario" />);
    if (currentRecord.isTransportadora) roleTabs.push(<Tab label={renderTabLabel("Transportadora", "transportadora")} key="isTransportadora" />);
    if (currentRecord.isFilial) roleTabs.push(<Tab label={renderTabLabel("Filial", "filial")} key="isFilial" />);
    if (currentRecord.isRepresentante) roleTabs.push(<Tab label={renderTabLabel("Representante", "representante")} key="isRepresentante" />);
    if (currentRecord.isContador) roleTabs.push(<Tab label={renderTabLabel("Contador", "contador")} key="isContador" />);
    if (currentRecord.isComissionado) roleTabs.push(<Tab label={renderTabLabel("Comissionado", "comissionado")} key="isComissionado" />);
    if (currentRecord.isAgencia) roleTabs.push(<Tab label={renderTabLabel("Agência", "agencia")} key="isAgencia" />);
    if (currentRecord.isFinanceira) roleTabs.push(<Tab label={renderTabLabel("Inst. Financeira", "financeira")} key="isFinanceira" />);
    if (currentRecord.isObra) roleTabs.push(<Tab label={renderTabLabel("Obra", "obra")} key="isObra" />);
    if (currentRecord.isOutro) roleTabs.push(<Tab label={renderTabLabel("Outro", "outro")} key="isOutro" />);
    if (currentRecord.isProspecto) roleTabs.push(<Tab label={renderTabLabel("Prospecto", "prospecto")} key="isProspecto" />);
    if (currentRecord.isAluno) roleTabs.push(<Tab label={renderTabLabel("Aluno", "aluno")} key="isAluno" />);
    if (currentRecord.isProfessor) roleTabs.push(<Tab label={renderTabLabel("Professor", "professor")} key="isProfessor" />);
    if (currentRecord.isIntermediador) roleTabs.push(<Tab label={renderTabLabel("Intermediador", "intermediador")} key="isIntermediador" />);
    return roleTabs;
  };

  // Mapear índice das abas de papéis baseado nas ativas
  const getRoleTabContent = (index: number) => {
    const roles: string[] = [];
    if (currentRecord.isCliente) roles.push('cliente');
    if (currentRecord.isFornecedor) roles.push('fornecedor');
    if (currentRecord.isFuncionario) roles.push('funcionario');
    if (currentRecord.isTransportadora) roles.push('transportadora');
    if (currentRecord.isFilial) roles.push('filial');
    if (currentRecord.isRepresentante) roles.push('representante');
    if (currentRecord.isContador) roles.push('contador');
    if (currentRecord.isComissionado) roles.push('comissionado');
    if (currentRecord.isAgencia) roles.push('agencia');
    if (currentRecord.isFinanceira) roles.push('financeira');
    if (currentRecord.isObra) roles.push('obra');
    if (currentRecord.isOutro) roles.push('outro');
    if (currentRecord.isProspecto) roles.push('prospecto');
    if (currentRecord.isAluno) roles.push('aluno');
    if (currentRecord.isProfessor) roles.push('professor');
    if (currentRecord.isIntermediador) roles.push('intermediador');

    // Subtrai as duas abas fixas ("Dados Gerais" = 0, "Informações Gerais" = 1)
    const targetRole = roles[index - 2];
    return targetRole || '';
  };

  return (
    <FormProvider {...methods}>
      <form 
        id="crud-form" 
        noValidate
        onSubmit={handleSubmit(
          (data) => {
            onSave(data);
          },
          (validationErrors) => {
            console.warn('Validação falhou! Erros no formulário:', validationErrors);
            showMessage('Por favor, corrija os erros sinalizados no formulário antes de salvar.', 'error');
          }
        )}
      >
        {/* Botões ocultos para acionamento remoto no rodapé do Modal */}
        <button id="crud-submit-btn" type="submit" style={{ display: 'none' }} />
        <button id="crud-reset-btn" type="button" style={{ display: 'none' }} onClick={() => reset(record)} />

        <Box sx={{ width: '100%' }}>
          
          {bloqueadoConsumidor && (
            <Alert severity="info" sx={{ mb: 2 }}>{MSG_CLIENTE_CONSUMIDOR}</Alert>
          )}
          {/* Cabeçalho Fixo do Formulário */}
          <Grid container spacing={2.5} sx={{ mb: 3 }}>
            <Grid size={{ xs: 12, sm: 2 }}>
              <Controller
                name="codigo"
                control={control}
                render={({ field }) => (
                  <TextField
                    {...field}
                    fullWidth
                    label="Código"
                    value={field.value || 'Automático'}
                    disabled
                    slotProps={{ input: { readOnly: true } }}
                  />
                )}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: tipoPessoa === 3 || watch('fisicaTipoJuridica') ? 5 : 10 }}>
              <Controller
                name="razaoSocial"
                control={control}
                render={({ field, fieldState: { error } }) => (
                  <TextField
                    {...field}
                    fullWidth
                    label="Nome / Nome Fantasia"
                    disabled={isBrowse}
                    required
                    error={!!error}
                    helperText={error?.message}
                  />
                )}
              />
            </Grid>
            {(tipoPessoa === 3 || watch('fisicaTipoJuridica')) && ( // VAL-DG-05: razão social também da física com característica
              <Grid size={{ xs: 12, sm: 5 }}>
                <Controller
                  name="apelido"
                  control={control}
                  render={({ field, fieldState: { error } }) => (
                    <TextField
                      {...field}
                      fullWidth
                      label="Razão Social"
                      disabled={isBrowse}
                      required
                      error={!!error}
                      helperText={error?.message}
                    />
                  )}
                />
              </Grid>
            )}
            {/* Tipo específico (RV-39b): só os tipos do tipo de pessoa (VAL-TE-02). */}
            <Grid size={{ xs: 12, sm: 4 }}>
              <Controller
                name="idTipoEspecificoEntidade"
                control={control}
                render={({ field, fieldState: { error } }) => (
                  <Lookup
                    tipo="tipoEspecificoEntidade"
                    label="Tipo específico"
                    endpoint={rotaTipoEspecifico(tipoPessoa)}
                    value={field.value ?? null}
                    onChange={(id) => { field.onChange(id); void aoEscolherTipoEspecifico(id); }}
                    disabled={isBrowse}
                    error={!!error}
                    helperText={error?.message}
                  />
                )}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 2 }}>
              <Controller
                name="ativo"
                control={control}
                render={({ field }) => (
                  <FormControlLabel
                    control={
                      <Switch
                        checked={field.value ?? true}
                        onChange={(e) => field.onChange(e.target.checked)}
                        disabled={isBrowse}
                        color="primary"
                      />
                    }
                    label="Ativo"
                    sx={{ mt: 0.5 }}
                  />
                )}
              />
            </Grid>
          </Grid>

          {/* Checkbox de Papéis Corporativos */}
          <Grid container spacing={2} sx={{ mb: 4 }}>
            <Grid size={{ xs: 12, sm: 3 }}>
              <Controller
                name="tipoPessoa"
                control={control}
                render={({ field, fieldState: { error } }) => (
                  <FormControl fullWidth required disabled={isBrowse} error={!!error}>
                    <InputLabel>Tipo de Pessoa</InputLabel>
                    <Select
                      {...field}
                      onChange={(ev) => {
                        const tipo = Number(ev.target.value);
                        field.onChange(tipo);
                        // OP-DG-01 / OP-DG-04 ao trocar o tipo de pessoa.
                        for (const [campo, valor] of Object.entries(aoTrocarTipoPessoa(tipo, getValues('razaoSocial')))) {
                          setValue(campo as keyof IEntidadeForm, valor as never, { shouldDirty: true });
                        }
                        // OP-TE-01: o tipo específico padrão do novo tipo de pessoa.
                        setValue('idTipoEspecificoEntidade',
                          tipoEspecificoPadrao(tipo, parTipoEspecificoFisica, parTipoEspecificoJuridica), { shouldDirty: true });
                      }}
                      label="Tipo de Pessoa"
                      disabled={isBrowse}
                    >
                      {tipoPessoaOptions.map((opt) => (
                        <MenuItem key={opt.value} value={opt.value}>
                          {opt.label === 'Fisica' ? 'Física (CPF)' :
                           opt.label === 'Juridica' ? 'Jurídica (CNPJ)' : opt.label}
                        </MenuItem>
                      ))}
                    </Select>
                    {error && (
                      <FormHelperText>{error.message}</FormHelperText>
                    )}
                  </FormControl>
                )}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 9 }}>
              <Box sx={{ 
                p: 1.5, 
                border: '1px solid', 
                borderColor: (errors.isCliente && !watch('isCliente')) ? 'error.main' : 'divider', 
                borderRadius: 1.5
              }}>
                <Typography variant="caption" sx={{ display: 'block', mb: 1, color: (errors.isCliente && !watch('isCliente')) ? 'error.main' : 'text.secondary', fontWeight: 600 }}>
                  Papéis Corporativos
                </Typography>
                <Grid container spacing={1}>
                  {[
                    { name: 'isCliente', label: 'Cliente' },
                    { name: 'isFornecedor', label: 'Fornecedor' },
                    { name: 'isFuncionario', label: 'Funcionário' },
                    { name: 'isTransportadora', label: 'Transportadora' },
                    { name: 'isComissionado', label: 'Comissionado' },
                    { name: 'isFilial', label: 'Filial' },
                    { name: 'isAgencia', label: 'Agência Bancária' },
                    { name: 'isFinanceira', label: 'Inst. Financeira' },
                    { name: 'isObra', label: 'Obra' },
                    { name: 'isRepresentante', label: 'Representante' },
                    { name: 'isOutro', label: 'Outro' },
                    { name: 'isProspecto', label: 'Prospecto' },
                    { name: 'isContador', label: 'Contador' },
                    { name: 'isAluno', label: 'Aluno' },
                    { name: 'isProfessor', label: 'Professor' },
                    { name: 'isIntermediador', label: 'Intermediador' },
                  ].map((role) => (
                    <Grid key={role.name}>
                      <Controller
                        name={role.name as any}
                        control={control}
                        render={({ field: { value, onChange, ...rest } }) => (
                          <FormControlLabel
                            control={
                              <Checkbox 
                                size="small"
                                checked={!!value} 
                                disabled={isBrowse}
                                onChange={(e) => onChange(e.target.checked)} 
                                {...rest}
                              />
                            }
                            label={<Typography variant="body2">{role.label}</Typography>}
                          />
                        )}
                      />
                    </Grid>
                  ))}
                </Grid>
                {errors.isCliente && !watch('isCliente') && (
                  <FormHelperText error sx={{ mt: 1 }}>{errors.isCliente.message}</FormHelperText>
                )}
              </Box>
            </Grid>
          </Grid>

          {/* Abas Principais */}
          <Box sx={{ borderBottom: 1, borderColor: 'divider', mb: 3 }}>
            <Tabs 
              value={activeMainTab} 
              onChange={(_, val) => setActiveMainTab(val)} 
              textColor="primary" 
              indicatorColor="primary"
              variant="scrollable"
              scrollButtons="auto"
              allowScrollButtonsMobile
            >
              <Tab label={renderTabLabel("Dados Gerais", "dados_gerais")} />
              <Tab label={renderTabLabel("Informações Gerais", "info_gerais")} />
              {renderRoleTabs()}
            </Tabs>
          </Box>

          {/* -------------------- ABA DADOS GERAIS -------------------- */}
          {activeMainTab === 0 && (
            <DadosGeraisTab isBrowse={isBrowse} />
          )}

          {/* -------------------- ABA INFORMAÇÕES GERAIS -------------------- */}
          {activeMainTab === 1 && (
            <InfoGeraisTab
              isBrowse={isBrowse}
              activeInfoTab={activeInfoTab}
              setActiveInfoTab={setActiveInfoTab}
            />
          )}

          {/* -------------------- ABAS DINÂMICAS DE PAPÉIS -------------------- */}
          {/* spec_fentidade_lookup EL-02: o backend dos papéis ainda não foi migrado. */}
          {/* spec_entidade_cliente_parte1: o papel Cliente já grava; os outros papéis seguem em migração. */}
          {getRoleTabContent(activeMainTab) === 'cliente' && (
            <PapelClienteTab isBrowse={isBrowse} idEntidade={Number(watch('idEntidade') || 0)} />
          )}
          {getRoleTabContent(activeMainTab) === 'fornecedor' && (
            <PapelFornecedorTab isBrowse={isBrowse} idEntidade={Number(watch('idEntidade') || 0)} />
          )}
          {getRoleTabContent(activeMainTab) === 'representante' && (
            <PapelRepresentanteTab isBrowse={isBrowse} idEntidade={Number(watch('idEntidade') || 0)} />
          )}
          {(getRoleTabContent(activeMainTab) === 'prospecto' || getRoleTabContent(activeMainTab) === 'outro') && (
            <PapelCategoriaTab key={getRoleTabContent(activeMainTab)} campo={getRoleTabContent(activeMainTab) as 'prospecto' | 'outro'}
              isBrowse={isBrowse} idEntidade={Number(watch('idEntidade') || 0)} />
          )}
          {getRoleTabContent(activeMainTab) === 'contador' && (
            <PapelContadorTab isBrowse={isBrowse} idEntidade={Number(watch('idEntidade') || 0)} />
          )}
          {getRoleTabContent(activeMainTab) === 'intermediador' && (
            <PapelIntermediadorTab isBrowse={isBrowse} idEntidade={Number(watch('idEntidade') || 0)} />
          )}
          {getRoleTabContent(activeMainTab) === 'agencia' && (
            <PapelAgenciaTab isBrowse={isBrowse} idEntidade={Number(watch('idEntidade') || 0)} />
          )}
          {getRoleTabContent(activeMainTab) !== '' && !PAPEIS_MIGRADOS.includes(getRoleTabContent(activeMainTab)) && (
            <PapelEmMigracao papel={NOME_PAPEL[getRoleTabContent(activeMainTab)] ?? getRoleTabContent(activeMainTab)} />
          )}
        </Box>
      </form>

      <Snackbar 
        open={toast.open} 
        autoHideDuration={4000} 
        onClose={() => setToast((prev) => ({ ...prev, open: false }))}
        anchorOrigin={{ vertical: 'top', horizontal: 'right' }}
      >
        <Alert 
          onClose={() => setToast((prev) => ({ ...prev, open: false }))} 
          severity={toast.severity} 
          variant="filled"
          sx={{ width: '100%' }}
        >
          {toast.message}
        </Alert>
      </Snackbar>
    </FormProvider>
  );
};

// Componente principal FEntidade ligado ao CadastroBasePage (OOP)
export const FEntidade: React.FC = () => {
  return (
    <CadastroBasePage<IEntidadeForm>
      config={new EntidadeCadastroConfig()}
      initialRecords={[]}
      renderForm={(mode, record, onSave) => (
        <EntidadeFormView mode={mode} record={record} onSave={onSave} />
      )}
    />
  );
};
