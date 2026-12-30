# Matriz de parâmetros (Regra 21)

> Fonte: `specs/parametros/inventario.json`, gerado por `scripts/parametros/extrair.py` a partir dos
> arquivos de `specs/parametros/manifesto-legado.txt`. Tipo, nível, objeto e valor no dev vêm de
> `GLOPARAMETRO` / `GLOPARAMETROVALOR` (banco de dev, 2026-12-28).
> A trava `ParametrosConferidosTests` (CI) reprova se: um parâmetro do inventário não tem linha; a
> linha `coberto` cita teste que não existe; a linha `lacuna` não aponta um RV existente; ou o total de
> lacunas difere do teto registrado no teste (só pode descer, e quem fecha uma lacuna baixa o teto).

**Status:** `coberto` = cada valor possível tem teste (enumerado: um por valor; booleano: os dois;
lookup: informado e ausente) e o comportamento segue o legado no servidor e na tela. `lacuna` = ainda
não conferido; fica no RV indicado até ser fechado.

**Total:** 65 parâmetros · cobertos 10 · lacunas 55.

| PAR | Constante (legado) | Chave no banco | Tipo | Nível | Valores / objeto | Valor no dev (Sistema) | Leituras no legado (arquivo:linha) | Status | Testes | RV |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| PAR-01 | `AcaoPadraoDoctoFinanceiro` | `AcaoPadraoDoctoFinanceiro` | Tipo enumerado | Perfil | PagarReceberTipo | (sem valor) | FConsultaParcelaFinanceiro.cs:198; Documento.cs:2531 | lacuna | — | RV-42 |
| PAR-02 | `AcaoPadraoLiquidacao` | `AcaoPadraoLiquidacao` | Tipo enumerado | Perfil | PagarReceberTipo | (sem valor) | OperacaoDocumentoBase.cs:995 | lacuna | — | RV-42 |
| PAR-03 | `AceitaCnpjCpfInvalido` | `AceitaCnpjCpfInvalido` | Booleano (SmallInt) | Sistema | True / False | False | VerificaEntidade.cs:37 | coberto | EntidadeCpfParametroTests.AceitaInvalido_ComTMaiusculoComoNoBanco_AceitaCpfInvalido, EntidadeCpfParametroTests.AceitaInvalidoDesligado_RecusaCpfInvalido, cpfCnpj.test.ts, EntidadeTelefoneContatoServiceTests.VAL_CO_02_CpfInvalido_SegueOPar03, telefonesContatos.test.ts | — |
| PAR-04 | `BloquearUsuarioTrocarConceito` | `BloquearUsuarioTrocarConceito` | Booleano (SmallInt) | Perfil | — | (sem valor) | FEntidade.cs:16021,16038 | lacuna | — | RV-31 |
| PAR-05 | `CalculoComissao` | `CalculoComissao` | Tipo enumerado | Filial | TIPOCALCULOCOMISSAO | (sem valor) | FEntidade.cs:15295 | lacuna | — | RV-37 |
| PAR-06 | `CentroCustoTransferenciaFiliais` | `CentroCustoTransferenciaFiliais` | Lookup | Filial | ICentroCusto | (sem valor) | OperacaoDocumentoBase.cs:283 | lacuna | — | RV-42 |
| PAR-07 | `ChequeEmpresaPorSuprimento` | `ChequeEmpresaPorSuprimento` | Booleano (SmallInt) | Filial | IDominio | (sem valor) | DominioPeriodo.cs:483 | lacuna | — | RV-41 |
| PAR-08 | `ClasseTransferenciaFiliais` | `ClasseTransferenciaFiliais` | Lookup | Filial | IClasse | (sem valor) | OperacaoDocumentoBase.cs:276 | lacuna | — | RV-42 |
| PAR-09 | `ClienteConsumidor` | `ClienteConsumidor` | Lookup | Empresa | IClienteConsulta | (sem valor) | FEntidade.cs:17405; Cliente.cs:1100; Entidade.cs:2435 | coberto | EntidadeParametrosTests.EP04_SemValor_Permite, EntidadeParametrosTests.EP04_AProprioClienteConsumidor_Recusa, parametrosEntidade.test.ts | RV-40 |
| PAR-10 | `ConceitoPadraoClienteNovo` | `ConceitoPadraoClienteNovo` | Lookup | Perfil | IClienteConceito | (sem valor) | Cliente.cs:226 | lacuna | — | RV-31 |
| PAR-11 | `CondicaoPagamentoGeracaoDoctoMovCartao` | `CondicaoPagamentoGeracaoDoctoMovCartao` | Lookup | Sistema | ICondicaoPagamento | 2 | Documento.cs:2302; formapagamentomovlista.cs:224 | lacuna | — | RV-42 |
| PAR-12 | `ContaBancoPadrao` | `ContaBancoPadrao` | Lookup | Filial | ICaixaBanco | (sem valor) | FormaMovInfoDeposito.cs:38; FormaMovInfoPix.cs:110; ParcelaBase.cs:531 | lacuna | — | RV-42 |
| PAR-13 | `ContaCaixaPadrao` | `ContaCaixaPadrao` | Lookup | Filial | ICaixaBanco | (sem valor) | FormaMovInfoDinheiro.cs:59 | lacuna | — | RV-43 |
| PAR-14 | `ControleCaixaTesouraria` | `ControleCaixaTesouraria` | Booleano (SmallInt) | Filial | — | (sem valor) | Dominio.cs:1052; DominioPeriodo.cs:325,475 | lacuna | — | RV-41 |
| PAR-15 | `ControleCartaoTipo` | `ControleCartaoTipo` | Tipo enumerado | Sistema | TipoControleCartao | Total | formapagamentomovlista.cs:428 | lacuna | — | RV-43 |
| PAR-16 | `CpfCnpjObrigatorio` | `CpfCnpjObrigatorio` | Tipo enumerado | Sistema | TipoValidacaoCampo 1159: NaoValidar (1160), Avisar (1161), BloquearSalvar (1162) | NaoValidar | GlobalUtil.cs:136 | coberto | EntidadeCpfParametroTests.NaoValidar_SemCpf_GravaSemAviso, EntidadeCpfParametroTests.Avisar_SemCpf_GravaEDevolveOAvisoDoLegado, EntidadeCpfParametroTests.Avisar_SemCnpj_AvisoComOTipoJuridica, EntidadeCpfParametroTests.BloquearSalvar_SemCpf_RecusaComAMensagemDoLegado, EntidadeCpfParametroTests.BloquearSalvar_ComCpf_GravaSemAviso | — |
| PAR-17 | `DescontoAcrescimoCondicaoPagto` | `DescontoAcrescimoCondicaoPagto` | Booleano (SmallInt) | Filial | — | (sem valor) | FCondicaoPagamento.cs:1308 | coberto | avisoDescontoAcrescimo.test.ts | RV-40 |
| PAR-18 | `DisponibilizaEntidadeEmpresa` | `DisponibilizaEntidadeEmpresa` | Booleano (SmallInt) | Sistema | True / False | True | FEntidade.cs:16856; Entidade.cs:901 | coberto | EntidadeCnaeEmpresaServiceTests.OP_EE_01_Par18Desligado_SoAEmpresaLogada, EntidadeCnaeEmpresaServiceTests.OP_EE_01_Par18Ligado_TambemAsOutrasDoGrupoComAcesso, EntidadeCnaeEmpresaServiceTests.UI_EE_02_Par18Ligado_ListaDoDtoEIgnorada, EntidadeCnaeEmpresaServiceTests.Par18Desligado_IncluiAlteraAtivoEExclui, cnaesEmpresas.test.ts | — |
| PAR-19 | `DisponibilizarClienteFilial` | `DisponibilizarClienteFilial` | Booleano (SmallInt) | Empresa | — | (sem valor) | Cliente.cs:285 | lacuna | — | RV-31 |
| PAR-20 | `DominioPadrao` | `DominioPadrao` | Lookup | Filial | IDominio | (sem valor) | Dominio.cs:1015; DominioPeriodo.cs:487; PeriodosAbertos.cs:489 | lacuna | — | RV-41 |
| PAR-21 | `FormaCobrancaGeracaoDoctoMovCartao` | `FormaCobrancaGeracaoDoctoMovCartao` | Lookup | Sistema | IFormaCobranca | 4 | Documento.cs:2329; DocumentoFinanceiroBase.cs:403; formapagamentomovlista.cs:240 | lacuna | — | RV-42 |
| PAR-22 | `HabilitaProcessoContabilizacao` | `HabilitaProcessoContabilizacao` | Booleano (SmallInt) | Sistema | — | (sem valor) | FCaixaBanco.cs:2630 | lacuna | — | RV-41 |
| PAR-23 | `IntegracaoPlugin` | `IntegracaoPlugin` | Lookup | Sistema | IIntegracaoPlugin | (sem valor) | Entidade.cs:2592 | lacuna | — | RV-45 |
| PAR-24 | `MoedaParaContagem` | `MoedaParaContagem` | String | Sistema | — | (sem valor) | FechamentoCaixaBase.cs:71,228 | lacuna | — | RV-41 |
| PAR-25 | `ObraControlada` | `ObraControlada` | Booleano (SmallInt) | Empresa | — | (sem valor) | FEntidade.cs:16421,16440 | lacuna | — | RV-36 |
| PAR-26 | `ObrigatorioDadosCartao` | `ObrigatorioDadosCartao` | Booleano (SmallInt) | Sistema | — | True | formapagamentomovlista.cs:427 | lacuna | — | RV-43 |
| PAR-27 | `OperacaoMovimentoCartao` | `OperacaoPadraoDocumentoMovimentoCartao` | Lookup | Filial | IOperacao | (sem valor) | DocumentoFinanceiroBase.cs:567; formapagamentomovlista.cs:214 | lacuna | — | RV-42 |
| PAR-28 | `OperacaoPadraoSangria` | `OperacaoPadraoSangria` | Lookup | Filial | IOperacao | (sem valor) | DominioPeriodoLacto.cs:161 | lacuna | — | RV-41 |
| PAR-29 | `OperacaoPadraoSuprimento` | `OperacaoPadraoSuprimento` | Lookup | Filial | IOperacao | (sem valor) | DominioPeriodoLacto.cs:160 | lacuna | — | RV-41 |
| PAR-30 | `OperacaoPagar` | `OperacaoPadraoDocumentoPagar` | Lookup | Filial | IOperacao | (sem valor) | DocumentoFinanceiroBase.cs:565 | lacuna | — | RV-42 |
| PAR-31 | `OperacaoReceber` | `OperacaoPadraoDocumentoReceber` | Lookup | Filial | IOperacao | (sem valor) | DocumentoFinanceiroBase.cs:566 | lacuna | — | RV-42 |
| PAR-32 | `PermiteAlterarCaixaConferido` | `PermiteAlterarCaixaConferido` | Booleano (SmallInt) | Filial | — | (sem valor) | MovimentoFinanceiro.cs:586 | lacuna | — | RV-43 |
| PAR-33 | `PermiteAlterarNaturezaMovtoCaixaBanco` | `PermiteAlterarNaturezaMovtoCaixaBanco` | Booleano (SmallInt) | Perfil | — | (sem valor) | FMovimentoCaixaBanco.cs:1585 | lacuna | — | RV-43 |
| PAR-34 | `PortadorPadrao` | `PortadorPadrao` | Lookup | Filial | IPortador | (sem valor) | Entidade.cs:2279; DocumentoFinanceiroBase.cs:286; OperacaoDocumentoBase.cs:242 | lacuna | — | RV-42 |
| PAR-35 | `ProjetosTranferenciaFiliais` | `ProjetosTranferenciaFiliais` | Lookup | Filial | IProjetos | (sem valor) | OperacaoDocumentoBase.cs:290 | lacuna | — | RV-42 |
| PAR-36 | `ReceberMedida1` | `ReceberMedida1` | Booleano (SmallInt) | Empresa | — | (sem valor) | GlobalUtil.cs:92 | lacuna | — | RV-44 |
| PAR-37 | `ReceberMedida2` | `ReceberMedida2` | Booleano (SmallInt) | Empresa | — | (sem valor) | GlobalUtil.cs:97 | lacuna | — | RV-44 |
| PAR-38 | `ReceberMedida3` | `ReceberMedida3` | Booleano (SmallInt) | Empresa | — | (sem valor) | GlobalUtil.cs:102 | lacuna | — | RV-44 |
| PAR-39 | `ReceberVolume` | `ReceberVolume` | Booleano (SmallInt) | Empresa | — | (sem valor) | GlobalUtil.cs:108 | lacuna | — | RV-44 |
| PAR-40 | `RequerAprovacaoLiquidarDoctoPagar` | `RequerAprovacaoLiquidarDoctoPagar` | Booleano (SmallInt) | Filial | — | (sem valor) | DocumentoMovto.cs:89,142 | lacuna | — | RV-42 |
| PAR-41 | `RequerLiberacaoDoctoPagar` | `RequerLiberacaoDoctoPagar` | Booleano (SmallInt) | Filial | — | (sem valor) | Documento.cs:165 | lacuna | — | RV-42 |
| PAR-42 | `SexoPadrao` | `SexoPadrao` | Tipo enumerado | Filial | SexoTipo | (sem valor) | EntidadeFisica.cs:84 | coberto | EntidadeDadosGeraisTests.Par42_SexoPadrao_LidoPeloNome, EntidadeDadosGeraisTests.Par42_SexoPadrao_SoNaInclusaoESemSexoInformado | — |
| PAR-43 | `SugerirDataAtual` | `SugerirDataAtual` | Booleano (SmallInt) | Empresa | — | (sem valor) | MovimentoFinanceiro.cs:150; OperacaoDocumentoBase.cs:158 | lacuna | — | RV-42 |
| PAR-44 | `TipoBloqueioCpfCnpjDuplicado` | `TipoBloqueioCpfCnpjDuplicado` | Tipo enumerado | Sistema | TipoValidacaoCampo | BloquearSalvar | Entidade.cs:437 | coberto | EntidadeParametrosTests.EP01_NaoValidar_NaoConfere, EntidadeParametrosTests.EP01_SemValor_NaoConfere, EntidadeParametrosTests.EP01_Avisar_GravaEDevolveOAviso, EntidadeParametrosTests.EP01_BloquearSalvar_Recusa, EntidadeParametrosTests.EP01_FiltraFisicaTipoJuridicaIeEIm, EntidadeParametrosTests.EP01_FuncionarioDemitido_NaoContaQuandoAEntidadeEFuncionario, parametrosEntidade.test.ts | RV-40 |
| PAR-45 | `TipoDimensaoMedida1` | `TipoDimensaoMedida1` | Lookup | Empresa | IMedidaDimensao | (sem valor) | GlobalUtil.cs:92 | lacuna | — | RV-44 |
| PAR-46 | `TipoDimensaoMedida2` | `TipoDimensaoMedida2` | Lookup | Empresa | IMedidaDimensao | (sem valor) | GlobalUtil.cs:97 | lacuna | — | RV-44 |
| PAR-47 | `TipoDimensaoMedida3` | `TipoDimensaoMedida3` | Lookup | Empresa | IMedidaDimensao | (sem valor) | GlobalUtil.cs:102 | lacuna | — | RV-44 |
| PAR-48 | `TipoEspecificoEntidadeFisica` | `TipoEspecificoEntidadeFisica` | Lookup | Empresa | ITipoEspecificoEntidade | (sem valor) | Entidade.cs:614 | lacuna | — | RV-39 |
| PAR-49 | `TipoEspecificoEntidadeJuridica` | `TipoEspecificoEntidadeJuridica` | Lookup | Empresa | ITipoEspecificoEntidade | (sem valor) | Entidade.cs:618 | lacuna | — | RV-39 |
| PAR-50 | `TipoPessoaPadraoEntidade` | `TipoPessoaPadraoEntidade` | Tipo enumerado | Empresa | EntidadeFisicaJuridica | (sem valor) | Entidade.cs:201 | coberto | parametrosEntidade.test.ts | RV-40 |
| PAR-51 | `TipoValidacaoInscricaoEstadual` | `TipoValidacaoInscricaoEstadual` | Tipo enumerado | Empresa | TipoValidacaoCampo | (sem valor) | Entidade.cs:345 | coberto | EntidadeDadosGeraisTests.Par51_NaoValidar_Passa, EntidadeDadosGeraisTests.Par51_Avisar_GravaComAviso, EntidadeDadosGeraisTests.Par51_BloquearSemValorOuNumero_Recusa, EntidadeDadosGeraisTests.Par51_SoConfereContribuinteDeJuridicaComInscricaoVazia | — |
| PAR-52 | `TipoValidacaoTipoEspecificoEntidade` | `TipoValidacaoTipoEspecificoEntidade` | Tipo enumerado | Empresa | TipoValidacaoCampo | (sem valor) | FEntidade.cs:19297 | lacuna | — | RV-39 |
| PAR-53 | `TipoValidacaoTipoEspecificoEntidadeCliente` | `TipoValidacaoTipoEspecificoEntidadeCliente` | Tipo enumerado | Empresa | TipoValidacaoCampo | (sem valor) | FEntidade.cs:19302 | lacuna | — | RV-39 |
| PAR-54 | `TipoValidacaoTipoEspecificoEntidadeFornecedor` | `TipoValidacaoTipoEspecificoEntidadeFornecedor` | Tipo enumerado | Empresa | TipoValidacaoCampo | (sem valor) | FEntidade.cs:19310 | lacuna | — | RV-39 |
| PAR-55 | `TrabalhaComDominio` | `TrabalhaComDominio` | Booleano (SmallInt) | Filial | — | (sem valor) | CaixaBanco.cs:804; Dominio.cs:1041; DominioPeriodo.cs:479; PeriodosAbertos.cs:210,254 | lacuna | — | RV-41 |
| PAR-56 | `UsaCentroCusto` | `UsaCentroCusto` | Booleano (SmallInt) | Filial | — | (sem valor) | FEntidade.cs:15292; FDocumento.cs:1754; FDocumentoManutencao.cs:445; FMovimentoCaixaBanco.cs:1699; OperacaoDocumentoBase.cs:576; SaldoRateio.cs:346 | lacuna | — | RV-42 |
| PAR-57 | `UsaClasse` | `UsaClasse` | Booleano (SmallInt) | Filial | — | (sem valor) | FEntidade.cs:15294; FDocumento.cs:1600,1755; FDocumentoManutencao.cs:446; FItemFinanceiro.cs:621; FMovimentoCaixaBanco.cs:1698; ItemFinanceiroOperacao.cs:73; OperacaoDocumentoBase.cs:575; SaldoRateio.cs:345 | lacuna | — | RV-42 |
| PAR-58 | `UsaProjeto` | `UsaProjeto` | Booleano (SmallInt) | Filial | — | (sem valor) | FEntidade.cs:15293; OperacaoDocumentoBase.cs:577; SaldoRateio.cs:347 | lacuna | — | RV-42 |
| PAR-59 | `ValidarNaturezaMovtoEntidade` | `ValidarNaturezaMovtoEntidade` | Booleano (SmallInt) | Empresa | — | (sem valor) | MovimentoFinanceiro.cs:775 | lacuna | — | RV-43 |
| PAR-60 | `VerificarCpfCnpjCadastrado` | `VerificarCpfCnpjCadastrado` | Booleano (SmallInt) | Sistema | — | True | EntidadeFisica.cs:114; EntidadeJuridica.cs:136 | coberto | EntidadeParametrosTests.EP02_Desligado_NaoConfere, EntidadeParametrosTests.EP02_Ligado_CpfNovoDuplicado_Recusa, EntidadeParametrosTests.EP02_Ligado_AlteracaoComCpfNovoDuplicado_Recusa | RV-40 |
| PAR-61 | `VerificarDocumentoExiste` | `VerificarDocumentoExiste` | Booleano (SmallInt) | Filial | — | (sem valor) | DocumentoFinanceiroBase.cs:347 | lacuna | — | RV-42 |
| PAR-62 | `VinculaCaixaBancoUsuario` | `VinculaCaixaBancoUsuario` | Booleano (SmallInt) | Sistema | — | (sem valor) | FCaixaBanco.cs:2414,2626; CaixaBanco.cs:188,787; FormaMovInfoDinheiro.cs:137; FormaMovInfoPix.cs:147 | lacuna | — | RV-43 |
| PAR-63 | `AcaoBairroEntidade` | `AcaoBairroEntidade` | Tipo enumerado | Sistema | TipoValidacaoCampo | (sem valor) | FEntidadeEndereco.cs:68; EntidadeEnderecoLista.cs:102 | coberto | EntidadeEnderecoServiceTests.AcaoBairroEntidade_TodosOsValores, EntidadeEnderecoServiceTests.VAL_EN_13_SemBairro_PorValorDoParametro, enderecos.test.ts | RV-38 |
| PAR-64 | `SugerirCepFilialEnderecoEntidade` | `SugerirCepFilialEnderecoEntidade` | Booleano (SmallInt) | Sistema | True / False | (sem valor) | EnderecoEditor.cs:361 | coberto | EntidadeEnderecoServiceTests.SugerirCepFilialEnderecoEntidade_TodosOsValores_OP_EN_01 | RV-38 |
| PAR-65 | `TipoLogradouroPadrao` | `TipoLogradouroPadrao` | Lookup | Sistema | ITipoLogradouro | 159 | EntidadeEndereco.cs:96 | coberto | EntidadeEnderecoServiceTests.TipoLogradouroPadrao_TodosOsValores, EntidadeEnderecoServiceTests.OP_EN_05_TipoVazio_RecebeOPadrao | RV-38 |
