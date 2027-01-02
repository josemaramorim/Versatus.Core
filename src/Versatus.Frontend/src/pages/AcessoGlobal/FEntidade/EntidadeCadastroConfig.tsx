
import { clienteParaBackend } from './cliente';
import { representanteParaBackend } from './representante';
import { fornecedorParaBackend } from './fornecedor';
import { agenciaParaBackend, contadorParaBackend, intermediadorParaBackend, papelCategoriaParaBackend } from './papeisSimples';
import { enderecoDoBackend, enderecoParaBackend } from './enderecos';
import { contatoDoBackend, contatoParaBackend, telefoneDoBackend, telefoneParaBackend } from './telefonesContatos';
import { cnaeDoBackend, cnaeParaBackend, empresaDoBackend, empresaParaBackend } from './cnaesEmpresas';
import { codigoOuNulo, contribuinteLido, dataDoBackend, temJuridica } from './dadosGerais';
import { Box, Chip, Tooltip } from '@mui/material';
import type { ZodTypeAny } from 'zod';
import type { IColunaConfig, IFiltroConfig } from '../../../types/cadastro';
import { BaseCadastroConfig } from '../../../types/cadastro';
import type { IEntidadeForm } from './types';
import { defaultValues } from './types';
import { entidadeSchema } from './schema';
import { buildApiEndpoint } from '../../../config/api';


function formatCpfCnpj(value: string | undefined): string {
  if (!value) return '';
  const clean = value.replace(/\D/g, '');
  if (clean.length === 11) {
    return clean.replace(/(\d{3})(\d{3})(\d{3})(\d{2})/, '$1.$2.$3-$4');
  }
  if (clean.length === 14) {
    return clean.replace(/(\d{2})(\d{3})(\d{3})(\d{4})(\d{2})/, '$1.$2.$3/$4-$5');
  }
  return value;
}

export class EntidadeCadastroConfig extends BaseCadastroConfig<IEntidadeForm> {
  override hasCompletoEndpoint = true;

  getTitulo(): string {
    return 'Entidade';
  }

  getApiEndpoint(): string {
    return buildApiEndpoint('/api/entidade');
  }

  getDefaultValues(): IEntidadeForm {
    return defaultValues;
  }

  /** Retorna o ID da entidade, evitando colisão com idCondicaoPagamento dos defaultValues */
  override getRecordId(record: any): any {
    if (!record) return undefined;
    const id = (record.idEntidade ?? Number(record.codigo)) || undefined;
    return id || undefined;
  }

  getValidationSchema(): ZodTypeAny {
    return entidadeSchema;
  }

  /** Transforma a resposta aninhada da API no formato plano do formulário */
  override mapBackendToForm(backend: any): IEntidadeForm {
    if (!backend) return defaultValues;

    const rawId = backend.idEntidade ?? backend.id ?? backend.codigo;
    // Backend C# (DEC-007) e frontend Zod usam a mesma convenção do legado: 2 = Fisica, 3 = Juridica.
    const mappedTipoPessoa = backend.tipoPessoa || 2;
    const pf = backend.pessoaFisica ?? {};
    const pj = backend.pessoaJuridica ?? {};
    const fisicaTipoJuridica = mappedTipoPessoa === 2 && !!pf.fisicaTipoJuridica;

    return {
      ...defaultValues,
      idEntidade: Number(rawId || 0),
      codigo: String(rawId || ''),
      // Nos campos da tela, `razaoSocial` é o Nome e `apelido` é a razão social (GLOENTIDADEJURIDICA.RAZAOSOCIAL).
      razaoSocial: backend.nome || '',
      apelido: pj.razaoSocial || '',
      tipoPessoa: mappedTipoPessoa,
      ativo: backend.ativo ?? true,
      cpf: backend.cpf || backend.pessoaFisica?.cpf || '',
      cnpj: backend.cnpj || backend.pessoaJuridica?.cnpj || '',
      rg: backend.rg || backend.pessoaFisica?.rg || '',
      // RV-39a — Dados gerais (DG-D3: 0 = não informado).
      rgEmissor: pf.orgaoEmissorRg || '',
      rgEmissao: dataDoBackend(pf.dataEmissaoRg),
      dataNascimento: dataDoBackend(pf.dataNascimento),
      sexo: codigoOuNulo(pf.sexo),
      estadoCivil: codigoOuNulo(pf.estadoCivil),
      idGrauInstrucao: codigoOuNulo(pf.idGrauInstrucao),
      idCidadeNascimento: codigoOuNulo(pf.idCidadeNascimento),
      fisicaTipoJuridica,
      regimeTributario: codigoOuNulo(pj.regimeTributario),
      enquadramento: codigoOuNulo(pj.enquadramento),
      naturezaJuridica: codigoOuNulo(backend.idNaturezaJuridica),
      contribuinteIcms: contribuinteLido(backend.contribuinteICMS, mappedTipoPessoa, fisicaTipoJuridica),
      anexarBoleto: !!backend.anexarBoletoEmailNfe,
      observacao: backend.observacao || '',
      idTipoEspecificoEntidade: codigoOuNulo(backend.idTipoEspecificoEntidade),
      isCliente: backend.isCliente || false,
      isFornecedor: backend.isFornecedor || false,
      isFuncionario: backend.isFuncionario || false,
      isTransportadora: backend.isTransportadora || false,
      isComissionado: backend.isComissionado || false,
      isAgencia: backend.isAgencia || backend.isAgenciaBancaria || false,
      isFinanceira: backend.isFinanceira || backend.isInstituicaoFinanceira || false,
      isFilial: backend.isFilial || false,
      isObra: backend.isObra || false,
      isRepresentante: backend.isRepresentante || false,
      isOutro: backend.isOutro || false,
      isProspecto: backend.isProspecto || false,
      isContador: backend.isContador || false,
      isAluno: backend.isAluno || false,
      isProfessor: backend.isProfessor || false,
      isIntermediador: backend.isIntermediador || backend.isIntermediadorComercial || false,
      inscricaoEstadual: backend.inscricaoEstadual || '',
      inscricaoMunicipal: backend.inscricaoMunicipal || '',
      inscricaoSuframa: backend.inscricaoSuframa || '',
      emailPrincipal: backend.emailPrincipal || backend.email || '',
      emailNfe: backend.emailNfe || backend.emailNFE || '',
      emailFinanceiro: backend.emailFinanceiro || '',
      emailVendas: backend.emailVendas || backend.emailVenda || '',
      emailCompras: backend.emailCompras || backend.emailCompra || '',
      homePage: backend.homePage || '',
      enderecos: (backend.enderecos || []).map(enderecoDoBackend),
      telefones: (backend.telefones || []).map(telefoneDoBackend),
      contatos: (backend.contatos || []).map(contatoDoBackend),
      cnaes: (backend.pessoaJuridica?.cnaes || []).map(cnaeDoBackend),
      empresas: (backend.empresas || []).map(empresaDoBackend),
    } as IEntidadeForm;
  }

  /** Transforma o formulário plano no DTO esperado pela API */
  override mapFormToBackend(form: IEntidadeForm): any {
    const rawId = Number(form.codigo || 0);
    // Backend C# (DEC-007) usa a mesma convenção do frontend Zod: 2 = Fisica, 3 = Juridica.
    const backendTipoPessoa = Number(form.tipoPessoa);
    const fisica = backendTipoPessoa === 2;
    const comJuridica = temJuridica(backendTipoPessoa, form.fisicaTipoJuridica);

    return {
      idEntidade: rawId,
      nome: form.razaoSocial || '',
      razaoSocial: comJuridica ? form.apelido || '' : null,
      email: form.emailPrincipal || '',
      emailNFE: form.emailNfe || '',
      emailFinanceiro: form.emailFinanceiro || '',
      emailVenda: form.emailVendas || '',
      emailCompra: form.emailCompras || '',
      homePage: form.homePage || '',
      observacao: form.observacao || '',
      inscricaoEstadual: form.inscricaoEstadual || '',
      inscricaoMunicipal: form.inscricaoMunicipal || '',
      inscricaoSuframa: form.inscricaoSuframa || '',
      ativo: form.ativo,
      tipoPessoa: backendTipoPessoa,
      cpf: form.cpf || '',
      cnpj: form.cnpj || '',
      rg: form.rg || '',
      // RV-39a — Dados gerais.
      idNaturezaJuridica: form.naturezaJuridica ?? null,
      contribuinteICMS: form.contribuinteIcms ?? null,
      idTipoEspecificoEntidade: form.idTipoEspecificoEntidade ?? null,
      anexarBoletoEmailNfe: !!form.anexarBoleto,
      sexo: fisica ? form.sexo ?? null : null,
      estadoCivil: fisica ? form.estadoCivil ?? null : null,
      dataNascimento: fisica && form.dataNascimento ? form.dataNascimento : null,
      orgaoEmissorRg: fisica ? form.rgEmissor || '' : null,
      dataEmissaoRg: fisica && form.rgEmissao ? form.rgEmissao : null,
      idGrauInstrucao: fisica ? form.idGrauInstrucao ?? null : null,
      idCidadeNascimento: fisica ? form.idCidadeNascimento ?? null : null,
      fisicaTipoJuridica: fisica && !!form.fisicaTipoJuridica,
      regimeTributario: comJuridica ? form.regimeTributario ?? null : null,
      enquadramento: comJuridica ? form.enquadramento ?? null : null,
      isCliente: form.isCliente || false,
      // spec_entidade_cliente_parte1: campos do papel só se a aba foi aberta; null = o servidor só garante as linhas da filial e da empresa.
      cliente: form.isCliente && form.cliente ? clienteParaBackend(form.cliente) : null,
      isFornecedor: form.isFornecedor || false,
      // spec_entidade_representante RP-D2: null = o servidor cria com os padrões ou deixa o gravado como está.
      representante: form.isRepresentante && form.representante ? representanteParaBackend(form.representante) : null,
      // spec_entidade_fornecedor_parte1 FN-D2: null = o servidor cria com os padrões ou deixa o gravado como está.
      fornecedor: form.isFornecedor && form.fornecedor ? fornecedorParaBackend(form.fornecedor) : null,
      // spec_entidade_prospecto_outro_contador PC-D2: null = o servidor cria com os padrões ou deixa o gravado como está.
      prospecto: form.isProspecto && form.prospecto ? papelCategoriaParaBackend(form.prospecto) : null,
      outro: form.isOutro && form.outro ? papelCategoriaParaBackend(form.outro) : null,
      contador: form.isContador && form.contador ? contadorParaBackend(form.contador, Number(form.tipoPessoa) === 3) : null,
      // spec_entidade_intermediador_agencia IA-D2: null = o servidor cria com os padrões ou deixa o gravado como está.
      intermediador: form.isIntermediador && form.intermediador ? intermediadorParaBackend(form.intermediador) : null,
      agencia: form.isAgencia && form.agencia ? agenciaParaBackend(form.agencia) : null,
      isFuncionario: form.isFuncionario || false,
      isTransportadora: form.isTransportadora || false,
      isComissionado: form.isComissionado || false,
      isAgencia: form.isAgencia || false,
      isFinanceira: form.isFinanceira || false,
      isFilial: form.isFilial || false,
      isObra: form.isObra || false,
      isRepresentante: form.isRepresentante || false,
      isOutro: form.isOutro || false,
      isProspecto: form.isProspecto || false,
      isContador: form.isContador || false,
      isAluno: form.isAluno || false,
      isProfessor: form.isProfessor || false,
      isIntermediador: form.isIntermediador || false,
      // spec_entidade_enderecos: a lista inteira vai junto e o servidor inclui, altera e exclui na mesma transação.
      enderecos: (form.enderecos || []).map(enderecoParaBackend),
      // spec_entidade_telefones_contatos: as duas listas inteiras vão junto (OP-TE-03 / OP-CO-03).
      telefones: (form.telefones || []).map(telefoneParaBackend),
      contatos: (form.contatos || []).map(contatoParaBackend),
      // spec_entidade_cnaes_empresas: CNAEs só da jurídica (ED-D5); empresas só na alteração (OP-EE-02). Na inclusão
      // o servidor vincula a empresa logada (OP-EE-01).
      cnaes: form.tipoPessoa === 3 ? (form.cnaes || []).map(cnaeParaBackend) : null,
      empresas: Number(form.idEntidade || 0) > 0 ? (form.empresas || []).map(empresaParaBackend) : null,
    };
  }

  // Parâmetro CpfCnpjObrigatorio = "Avisar e deixar seguir": o servidor grava e devolve o aviso do legado.
  // e TipoBloqueioCpfCnpjDuplicado = "Avisar" (spec_entidade_parametros EP-01): os dois avisos juntos, como o legado.
  override getAvisoAposGravar(dados: any): string | null {
    // + VAL-EN-13: aviso do bairro (AcaoBairroEntidade = Avisar ou sem valor)
    // + VAL-DG-06: aviso da inscrição estadual (TipoValidacaoInscricaoEstadual = Avisar)
    // + VAL-TE-03: aviso do tipo específico vazio (PAR-52/53/54 = Avisar), que o legado mostrava antes de gravar
    const avisos = [
      dados?.avisoTipoEspecifico, dados?.mensagemValidacaoIE, dados?.mensagemValidacaoCpfCnpj, dados?.avisoBloqueioCpfCnpj, dados?.avisoBairro,
      dados?.avisoContador, // PC-D5
      dados?.avisoAgencia, // IA-D4
    ].filter(Boolean);
    return avisos.length ? avisos.join('\r\n') : null;
  }

  getColunas(): IColunaConfig<IEntidadeForm>[] {
    return [
      {
        header: 'Nome',
        field: 'razaoSocial',
        sortable: true
      },
      {
        header: 'Tipo Pessoa',
        field: 'tipoPessoa',
        width: 140,
        sortable: true,
        renderCell: (record) => (record.tipoPessoa === 2 ? 'Física' : 'Jurídica')
      },
      {
        header: 'CPF / CNPJ',
        field: 'cpf',
        width: 180,
        renderCell: (record) => {
          const rawValue = record.tipoPessoa === 2 ? record.cpf : record.cnpj;
          return formatCpfCnpj(rawValue);
        }
      },
      {
        header: 'Tipo da Entidade',
        field: 'role',
        width: 320,
        renderCell: (record) => {
          const roles: string[] = [];
          if (record.isCliente) roles.push('Cliente');
          if (record.isFornecedor) roles.push('Fornecedor');
          if (record.isFuncionario) roles.push('Funcionário');
          if (record.isTransportadora) roles.push('Transportadora');
          if (record.isComissionado) roles.push('Comissionado');
          if (record.isFilial) roles.push('Filial');
          if (record.isRepresentante) roles.push('Representante');
          if (record.isContador) roles.push('Contador');
          if (record.isAgencia) roles.push('Agência');
          if (record.isFinanceira) roles.push('Inst. Financeira');
          if (record.isObra) roles.push('Obra');
          if (record.isOutro) roles.push('Outro');
          if (record.isProspecto) roles.push('Prospecto');
          if (record.isAluno) roles.push('Aluno');
          if (record.isProfessor) roles.push('Professor');
          if (record.isIntermediador) roles.push('Intermediador');

          if (roles.length === 0) {
            return <Chip label="Geral" variant="outlined" size="small" sx={{ borderRadius: 1 }} />;
          }

          const visibleRoles = roles.slice(0, 2);
          const hiddenRoles = roles.slice(2);

          return (
            <Box sx={{ display: 'flex', gap: 0.7, flexWrap: 'wrap', alignItems: 'center' }}>
              {visibleRoles.map((role, idx) => (
                <Chip
                  key={idx}
                  label={role}
                  color="primary"
                  variant="outlined"
                  size="small"
                  sx={{ borderRadius: 1, fontWeight: 500 }}
                />
              ))}
              {hiddenRoles.length > 0 && (
                <Tooltip title={hiddenRoles.join(', ')} arrow placement="top">
                  <Chip
                    label={`+${hiddenRoles.length}`}
                    size="small"
                    sx={{ 
                      borderRadius: 1, 
                      bgcolor: 'action.hover', 
                      color: 'text.secondary',
                      fontWeight: 600,
                      cursor: 'pointer'
                    }}
                  />
                </Tooltip>
              )}
            </Box>
          );
        }
      },
      {
        header: 'Situação',
        field: 'ativo',
        width: 120,
        sortable: true,
        renderCell: (record) => (
          <Box
            component="span"
            sx={{
              fontWeight: 600,
              color: record.ativo ? 'success.main' : 'error.main'
            }}
          >
            {record.ativo ? 'Ativo' : 'Inativo'}
          </Box>
        )
      }
    ];
  }

  getFiltros(): IFiltroConfig[] {
    return [
      {
        field: 'codigo',
        label: 'Código',
        type: 'text'
      },
      {
        field: 'razaoSocial',
        label: 'Nome / Razão Social',
        type: 'text'
      },
      {
        field: 'tipoPessoa',
        label: 'Tipo de Pessoa',
        type: 'select',
        options: [
          { label: 'Física', value: 2 },
          { label: 'Jurídica', value: 3 }
        ]
      },
      {
        field: 'role',
        label: 'Tipo de Entidade (Papel)',
        type: 'select',
        multiple: true,
        options: [
          { label: 'Cliente', value: 'isCliente' },
          { label: 'Fornecedor', value: 'isFornecedor' },
          { label: 'Funcionário', value: 'isFuncionario' },
          { label: 'Transportadora', value: 'isTransportadora' },
          { label: 'Comissionado', value: 'isComissionado' },
          { label: 'Filial', value: 'isFilial' },
          { label: 'Representante', value: 'isRepresentante' },
          { label: 'Contador', value: 'isContador' },
          { label: 'Agência Bancária', value: 'isAgencia' },
          { label: 'Inst. Financeira', value: 'isFinanceira' },
          { label: 'Obra', value: 'isObra' },
          { label: 'Prospecto', value: 'isProspecto' },
          { label: 'Aluno', value: 'isAluno' },
          { label: 'Professor', value: 'isProfessor' },
          { label: 'Intermediador', value: 'isIntermediador' }
        ]
      }
    ];
  }

  // Gancho opcional para processamento antes de salvar (OOP)
  override beforeSave(record: IEntidadeForm): IEntidadeForm {
    console.log('FEntidade - Executando processamento pré-salvamento:', record.codigo);
    // A limpeza da OP-DG-04 (LimparEdicaoPessoa) acontece ao trocar o tipo de pessoa ou a característica de
    // jurídica (index.tsx), como no legado; aqui só o CNPJ, que a física não tem.
    if (record.tipoPessoa === 2) return { ...record, cnpj: '' };
    return record;
  }
}
