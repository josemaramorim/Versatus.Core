# Análise E4 — Documento financeiro (lado da parcela)

> **Tarefa:** E4-T02 (`tipo: analysis`) · **Data:** 2026-12-23 · **Depende de:** E4-T01
> Alimenta `matriz-rtv.md#E4-parcela` (`VAL-E4-27..43`) e `matriz-rot.md#E4-parcela`
> (`OP-E4-17..28` + `CALC-E4-13..25` + máquina de estados da parcela). Continua a numeração do
> E4-T01 (`analysis/E4-documento.md`). Colunas conferidas contra `legacy-schema/fin_columns.txt`;
> PKs, FKs, índices, triggers, CHECKs, defaults e contagem de linhas consultados no banco de dev
> (`localhost\SQLEXPRESS2008`, só leitura, 2026-12-23).

---

## 0. Escopo (decisão do usuário, 2026-12-23 — D1 do E4-T01)

T02 = `DocumentoParcela` (2111) + `DocumentoParcelaLista` (308) + `DocumentoParcelaListaLanguage` (19) +
`DocumentoParcelaManutencao` (855) + `DocumentoParcelaImage` (139) + `DocumentoParcelaImageLista` (55) +
`DocumentoMovto` (790) + `DocumentoMovtoLista` (128) + `DoctoMovtoItemFinanceiro` (273) +
`DoctoMovtoItemFinanceiroLista` (143).

**Incluída por herança: `ParcelaBaseLista` (1063).** `DocumentoParcelaLista` herda dela, e é nela que estão a
geração das parcelas pela condição de pagamento, o recálculo dos valores, o vencimento padrão e a
propagação de portador e forma de cobrança — o objetivo original do E4-T01 citava "geração de parcelas pela
condição de pagamento". O E1 auditou `ParcelaBase`/`ParcelaGeral`, mas **não** a `ParcelaBaseLista`
(nenhuma linha nas matrizes). Ela é base também de 9 listas de outros módulos (distribuição, contrato,
frota, OS, RH, CT-e, MDF-e, NFS-e); aqui se audita tudo, e cada método é marcado com o dono do uso
(§3.3). Destino: serviço de geração de parcelas (`GeracaoParcelasService`, já previsto no E1 —
`analysis/E1-bases.md §2.5`), sem a classe `*Lista` (Artigo V).

Herança: `DocumentoParcela : ParcelaBase` (E1 — `VAL-E1-13..28`, `OP-E1-10`, `CALC-E1-07/08`)
`: ParcelaGeral : ObjectMaster`. `DocumentoMovto : ObjectGenerated` (framework — `ValidarOrigemGerador`:
sem origem geradora → `ObjetoGeradorNaoInformado`). O `ValidarVinculoCaixaBancoUsuario` vem do framework
e é a `VAL-E3-09`.

**Fora desta análise:** a tela (`FDocumento`, `FLiquidacaoDocumento`) — E4-T09 / E6; a aprovação da parcela a
pagar (`View/AprovacaoDoctoPagarView`, que grava `DOCUMENTOAPROVADO` por SQL) — **E14**, já no plano.

---

## 1. Classes auditadas e destino

| Legado | Tabela | Papel | Destino |
| :--- | :--- | :--- | :--- |
| `DocumentoParcela` | `FINDOCUMENTOPARCELA` | **O título** (RN-05-001): vencimento, valor, situação, portador, cobrança, valores liquidado/cancelado/revertido, boleto | `Domain/Documentos/DocumentoParcela.cs` (POCO, herda `ParcelaBase` do E1-T02) — filho do agregado `Documento` |
| `ParcelaBaseLista` + `DocumentoParcelaLista` | — | Geração, recálculo, validação da lista, defaults | `GeracaoParcelasService` + regras no serviço do documento |
| `DocumentoParcelaManutencao` | `FINDOCUMENTOPARCELA` (mesma linha) | Escrita parcial da parcela (proxy sobre a `DocumentoParcela` carregada) | **Não vira POCO**: operação de atualização parcial no handler (`OP-E4-22`) |
| `DocumentoParcelaImage` (+`Lista`) | `FINDOCUMENTOPARCELAIMAGEM` | Imagem do código de barras do boleto | **E14** (POCO + mapping só quando o E14 migrar) |
| `DocumentoMovto` (+`Lista`) | `FINDOCUMENTOMOVTO` | Movimento da parcela (liquidação/estorno) — atualiza parcela e documento | POCO + regra no handler de liquidação (**E6**) e estorno (**E7**); E4 define a entidade e o mapping |
| `DoctoMovtoItemFinanceiro` (+`Lista`) | `FINDOCTOMOVTOITEMFINANCEIRO` | Itens financeiros aplicados no movimento | POCO filho do movimento |
| `DocumentoParcelaListaLanguage` | — | 3 mensagens | **órfãs** (Q15) — não migram |

---

## 2. Mapa coluna → propriedade (89 colunas, 4 tabelas)

As 4 tabelas estão **vazias** no banco de dev (0 linhas). Sem CHECK nem default. **`FINDOCUMENTOPARCELA`
tem trigger** (`TRGFINDOCUMENTOPARCELA`, ativa — §4).

### 2.1 `FINDOCUMENTOPARCELA` (55) → `DocumentoParcela`

PK **`(IDGLOFILIAL, IDFINDOCUMENTOPARCELA)` — filial em 1º**; sequencial por filial
(`AutoSequencial("IdDocumentoParcela", Filial)`). Índice `IDX_FINDOCUMENTOPARCELA2 (IDGLOFILIAL, IDFINDOCUMENTO,
IDFINDOCUMENTOPARCELA)`. **Não há UNIQUE em `(documento, NUMEROPARCELA)`** — a unicidade do número é a `VAL-E1-21`.
FKs: `FINDOCUMENTO (IDFINDOCUMENTO, IDGLOFILIAL)`, `GLOPORTADOR (IDGLOPORTADOR, IDGLOFILIAL)`, `GLOFORMACOBRANCA`,
`FINCONTABANCARIA (IDFINCAIXABANCO, IDGLOFILIAL)`, `FINCOBRADOR (IDFINCOBRADOR, IDGLOFILIAL)`, `GLOBANCO`,
`GLOUSUARIO` (aprovação), `GLOINDICEECONOMICO`, `FINPROGRAMACAOCOBRANCA (IDFINPROGRAMACAOCOBRANCAULTIMO,
IDGLOFILIAL)`, `GLOTIPOENUMERADO` (situação, tipo de registro, status do e-mail).

`[E14]` = coluna de boleto/remessa, mapeada no E4 (a tabela é uma só) mas **escrita só pelo E14** (CLR-03).

| Coluna | Tipo | Nulo | Propriedade | Observação |
| :--- | :--- | :--- | :--- | :--- |
| `IDFINDOCUMENTOPARCELA` | int | NO | `IdDocumentoParcela` | sequencial da filial |
| `IDGLOFILIAL` | int | NO | `IdFilial` | 1ª coluna da PK |
| `IDFINDOCUMENTO` | int | NO | `IdDocumento` | |
| `NUMEROPARCELA` | int | NO | `NumeroParcela` | `VAL-E1-17..21` |
| `ATIVO` | smallint | NO | `Ativo` | `bool`, `true` ao criar |
| `IDSITUACAO` | int | NO | `IdSituacao` | `SituacaoDocumento`; nasce `Aberto` (83); `CALC-E4-16` |
| `IDTIPOREGISTRO` | int | NO | `TipoRegistro` | `RegistroDocumentoTipo`; nasce `Normal` |
| `IDGLOPORTADOR` | int | NO | `IdPortador` | default no `Validate` (`VAL-E4-32/33`) |
| `DATAVENCIMENTO` | datetime | NO | `DataVencimento` | |
| `VALOR` | numeric(23,8) | NO | `Valor` | |
| `VALORLIQUIDADO` | numeric(23,8) | YES | `ValorLiquidado` | escrito pelo movimento (`OP-E4-23`) |
| `VALORREVERTIDO` | numeric(23,8) | YES | `ValorRevertido` | escrito pela reversão (E8) |
| `BOLETO` | smallint | NO | `Boleto` | `[E14]`; `false` limpa os campos do boleto (`VAL-E4-34`) |
| `NOSSONUMERO` | varchar(20) | YES | `NossoNumero` | `[E14]` |
| `CODIGOBARRA` | varchar(60) | YES | `CodigoBarras` | `[E14]` |
| `VALORCONVERTIDO` | numeric(23,8) | YES | `ValorConvertido` | calculado no persist (`CALC-E4-15`), só leitura |
| `IDGLOINDICEECONOMICO` | int | YES | — | **sem `TableColumn` no legado: nunca gravada** (Q2, `DÚVIDA-E4-9`) |
| `DATAULTIMALIQUIDACAO` | datetime | YES | `DataUltimaLiquidacao` | movimento (`OP-E4-23`, Q7) |
| `ITEMFINANCEIROCONVERTIDO` | numeric(23,8) | YES | `ItemFinanceiroConvertido` | movimento (Q5) |
| `ITEMFINANCEIRO` | numeric(23,8) | YES | `ItemFinanceiro` | movimento (Q5) |
| `AVISTA` | smallint | YES | `AVista` | `bool` |
| `IDGLOFORMACOBRANCA` | int | NO | `IdFormaCobranca` | default do documento (`OP-E4-19`) |
| `DIGITONOSSONUMERO` | varchar(1) | YES | `NossoNumeroDigito` | `[E14]` |
| `IDFINCAIXABANCO` | int | YES | `IdCaixaBanco` | `[E14]` (conta do boleto) |
| `DATACOBRANCA` | datetime | YES | `DataCobranca` | default = vencimento no persist (Q17) |
| `HORACOBRANCA` | datetime | YES | `HoraCobranca` | |
| `IDFINCOBRADOR` | int | YES | `IdCobrador` | |
| `VALORCANCELADO` | numeric(23,8) | YES | `ValorCancelado` | cancelamento (`OP-E4-10`) |
| `IDGLOUSUARIOAPROVACAO` | int | YES | `IdUsuarioAprovacao` | aprovação (E14) |
| `DATAAPROVACAO` | datetime | YES | `DataAprovacao` | idem |
| `HORAAPROVACAO` | datetime | YES | `HoraAprovacao` | idem |
| `DOCUMENTOAPROVADO` | smallint | NO | `DocumentoAprovado` | `bool`; desaprovado pela liquidação (`OP-E4-23`) |
| `IDGLOBANCO` | int | YES | `IdBanco` | dados do favorecido (depósito) |
| `NUMEROAGENCIA` | varchar(4) | YES | `NumeroAgencia` | idem |
| `DIGITOAGENCIA` | varchar(1) | YES | `DigitoAgencia` | idem |
| `CONTACORRENTE` | varchar(10) | YES | `ContaCorrente` | idem |
| `DIGITOCONTA` | varchar(2) | YES | `DigitoConta` | idem |
| `FAVORECIDO` | varchar(50) | YES | `Favorecido` | idem |
| `TIPOCONTA` | varchar(20) | YES | `TipoConta` | idem |
| `CPFCNPJFAVORECIDO` | varchar(20) | YES | `CpfCnpjFavorecido` | idem |
| `COMPLEMENTO` | varchar(50) | YES | `Complemento` | idem |
| `IDFINPROGRAMACAOCOBRANCAULTIMO` | int | YES | `IdProgramacaoCobrancaUltimo` | E12 |
| `LINHADIGITAVEL` | varchar(100) | YES | `LinhaDigitavel` | `[E14]` |
| `CODIGOBARRAFORMATADO` | varchar(100) | YES | `CodigoBarraFormatado` | `[E14]` |
| `NOSSONUMEROFORMATADO` | varchar(30) | YES | `NossoNumeroFormatado` | `[E14]` |
| `AGENCIACODIGOCEDENTEFORMATADO` | varchar(20) | YES | `AgenciaCodigoCedenteFormatado` | `[E14]` |
| `NOMEARQUIVOREMESSA` | varchar(20) | YES | `NomeArquivoRemessa` | `[E14]` |
| `DATAREMESSA` | datetime | YES | `DataArquivoRemessa` | `[E14]` |
| `HORAREMESSA` | datetime | YES | `HoraArquivoRemessa` | `[E14]` |
| `DATAPROCESSAMENTOBOLETO` | datetime | YES | `DataProcessamentoBoleto` | `[E14]` |
| `INSTRUCAOCOMPLEMENTAR` | varchar(100) | YES | `InstrucaoComplementar` | `[E14]` |
| `MENSAGEMERROENVIOEMAILBOLETO` | text | YES | `MensagemErroEnvioEmailBoleto` | `[E14]` |
| `IDBOLETOENVIADOEMAIL` | int | YES | `StatusEnvioEmailBoleto` | `[E14]`; `StatusEnvioMailNFE`, nasce `AguardandoEnvio` |
| `NOSSONUMEROSEQUENCIAL` | numeric(17,2) | YES | `NossoNumeroSequencial` | `[E14]` |
| `REMESSA` | smallint | YES | `Remessa` | `[E14]`; `false` limpa os campos da remessa (`VAL-E4-35`) |

### 2.2 `FINDOCUMENTOPARCELAIMAGEM` (3) → `DocumentoParcelaImage` `[E14]`

PK `(IDFINDOCUMENTOPARCELA, IDGLOFILIAL)`; FK `FINDOCUMENTOPARCELA (IDGLOFILIAL, IDFINDOCUMENTOPARCELA)`, `GLOFILIAL`.

| Coluna | Tipo | Nulo | Propriedade |
| :--- | :--- | :--- | :--- |
| `IDFINDOCUMENTOPARCELA` | int | NO | `IdDocumentoParcela` |
| `IDGLOFILIAL` | int | NO | `IdFilial` |
| `IMAGEMBARRABOLETO` | image | YES | `ImagemBarraBoleto` (`byte[]`) |

### 2.3 `FINDOCUMENTOMOVTO` (20) → `DocumentoMovto`

PK **`(IDFINDOCUMENTOMOVTO, IDGLOFILIALMOVTO)`** — a filial da PK é a **do movimento**, não a da parcela.
O legado declara `AutoSequencial("IdDocumentoMovto", Filial)` com `Ambiente.IdFilial` = filial **do documento**
(`AssimilarLiquidacao:663`) — os dois só coincidem porque o movimento de outra filial não é gravado aqui (Q6).
Índices `IDX_FINDOCUMENTOMOVTO01 (IDGLOFILIAL, IDFINDOCUMENTOPARCELA, IDPROCESSOORIGEM, IDORIGEM, DATAMOVTO, …)` e
`IDX_FINDOCUMENTOMOVTO02 (IDGLOFILIALMOVTO, IDORIGEM, IDPROCESSOORIGEM, …)`. FKs: `FINDOCUMENTOPARCELA (IDGLOFILIAL,
IDFINDOCUMENTOPARCELA)`, `GLOFILIAL (IDGLOFILIALMOVTO)`, `GLOOPERACAO`, `GLOINDICEECONOMICO (IDGLOINDICELIQUIDACAO)`,
`GLOPORTADOR (IDGLOPORTADOR, IDGLOFILIAL)`, `FINCOBRADOR`, `GLOTIPOENUMERADO` (tipo, processo origem).

| Coluna | Tipo | Nulo | Propriedade | Observação |
| :--- | :--- | :--- | :--- | :--- |
| `IDFINDOCUMENTOMOVTO` | int | NO | `IdDocumentoMovto` | sequencial |
| `IDGLOFILIALMOVTO` | int | NO | `IdFilialMovimento` | filial onde foi liquidado |
| `IDGLOFILIAL` | int | NO | `IdFilial` | filial do documento |
| `IDFINDOCUMENTOPARCELA` | int | NO | `IdDocumentoParcela` | |
| `IDGLOOPERACAO` | int | NO | `IdOperacao` | operação da liquidação |
| `IDFINLIQUIDACAOESTORNO` | int | YES | — | **sem `TableColumn`: nunca gravada** (Q3) — a liquidação fica em `IDORIGEM`/`IDPROCESSOORIGEM` |
| `IDTIPODOCTOMOVTO` | int | NO | `TipoMovimento` | `TipoDocumentoMovimento` (Liquidacao/Estorno) |
| `IDGLOINDICELIQUIDACAO` | int | NO | `IdIndiceLiquidacao` | índice padrão do sistema na liquidação |
| `DATAMOVTO` | datetime | NO | `DataMovimento` | |
| `VALOR` | numeric(23,8) | NO | `Valor` | |
| `VALORMOVTO` | numeric(23,8) | NO | `ValorMovimento` | valor com itens financeiros |
| `VALORMOVTOCONVERTIDO` | numeric(23,8) | YES | `ValorMovimentoConvertido` | `CALC-E4-23` |
| `VARIACAOCAMBIAL` | numeric(23,8) | YES | `VariacaoCambial` | `CALC-E4-23` |
| `VALORCONVERTIDO` | numeric(23,8) | YES | `ValorConvertido` | `CALC-E4-23` |
| `IDGLOPORTADOR` | int | NO | `IdPortador` | **lido da parcela** (getter sem campo próprio) |
| `IDPROCESSOORIGEM` | int | NO | `IdProcessoOrigem` | `ObjectGenerated` |
| `IDORIGEM` | int | NO | `IdOrigem` | `ObjectGenerated` |
| `IDFINCOBRADOR` | int | YES | `IdCobrador` | da parcela |
| `IDGLOUSUARIOAPROVACAO` | int | YES | `IdUsuarioAprovacao` | copiado da parcela (`OP-E4-23`) |
| `DATAAPROVACAO` | datetime | YES | `DataAprovacao` | idem |

### 2.4 `FINDOCTOMOVTOITEMFINANCEIRO` (11) → `DoctoMovtoItemFinanceiro`

PK `(IDFINITEMFINANCEIRO, IDFINDOCUMENTOMOVTO, IDGLOFILIALMOVTO)` — **sem sequencial**; o mesmo item não repete no
movimento. FKs `FINDOCUMENTOMOVTO (IDFINDOCUMENTOMOVTO, IDGLOFILIALMOVTO)`, `FINITEMFINANCEIRO`, `GLOTIPOENUMERADO`.

| Coluna | Tipo | Nulo | Propriedade |
| :--- | :--- | :--- | :--- |
| `IDFINITEMFINANCEIRO` | int | NO | `IdItemFinanceiro` |
| `IDFINDOCUMENTOMOVTO` | int | NO | `IdDocumentoMovto` |
| `IDGLOFILIALMOVTO` | int | NO | `IdFilialMovimento` |
| `IDAPLICAR` | int | NO | `IdAplicar` |
| `IDAPLICACAO` | int | NO | `IdAplicacao` |
| `DIAS` | int | YES | `Dias` |
| `VALOR` | numeric(23,8) | NO | `Valor` (valor/percentual do item) |
| `VALORCALCULADO` | numeric(23,8) | NO | `ValorCalculado` |
| `VALORORIGINAL` | numeric(23,8) | YES | `ValorOriginal` (valor do cadastro do item) |
| `VALORCALCULADOORIGINAL` | numeric(23,8) | YES | `ValorCalculadoOriginal` |
| `APLICARCOMISSAO` | smallint | NO | `AplicarComissao` (`bool`, `false` ao criar) |

---

## 3. Comportamento

### 3.1 Resumo por classe

| Classe | Validações | Operações | Cálculos |
| :--- | :--- | :--- | :--- |
| `DocumentoParcela` | `VAL-E4-32..35` (+ base `VAL-E1-13..28`, `VAL-E3-09`); `[E14]` `VAL-E4-37..41` | `OP-E4-17`, `26 [E14]`, `27` | `CALC-E4-13..16` |
| `ParcelaBaseLista` + `DocumentoParcelaLista` | `VAL-E4-27..31, 36`; `42 [E5]`, `43 [outros módulos]` | `OP-E4-18..21`, `27` | `CALC-E4-17..20` |
| `DocumentoParcelaManutencao` | — (efeitos do `Assimilar` = `VAL-E4-34/35`) | `OP-E4-22` | — |
| `DocumentoMovto` (+`Lista`) | origem geradora (framework) | `OP-E4-23..25` | `CALC-E4-21, 23..25` |
| `DoctoMovtoItemFinanceiro` (+`Lista`) | PK (item único no movimento) | parte do `OP-E4-24` | `CALC-E4-22` |
| `DocumentoParcelaImage` | — | parte do `OP-E4-26 [E14]` | — |
| Banco — `TRGFINDOCUMENTOPARCELA` | — | `OP-E4-28` | — |

### 3.2 Ordem de validação das parcelas (dentro do `Documento.Validate` — `E4-documento.md §3`)

`Parcelas.ValidateItems` → `ListPersist.ValidateItems` (valida cada parcela: `DocumentoParcela.Validate` →
`ValidarVinculoCaixaBancoUsuario` (Q8) → `ParcelaBase.Validate` (`VAL-E1-13..28`) → portador (`VAL-E4-32/33`))
→ total das parcelas (`VAL-E4-27`, lança sozinho) → datas por parcela (`VAL-E4-28..31`, acumuladas numa
mensagem só, prefixo *"Para a(s) parcela(s) abaixo, verificar o(s) seguinte(s) erro(s):"*).

### 3.3 `ParcelaBaseLista` — dono de cada método

| Método | Usado por | Destino |
| :--- | :--- | :--- |
| `Add` (override), `AddParcela`, `SetParcelasCondicaoPagto`, `ArredondarParcela`, `RecalcularValorParcela`, `RetornarDataVecto`, `TotalDigitado`, `GetCondicaoPagamentoValida`, `SetPortadorParcela`, `SetCobrancaParcela(object, …)`, `SetarParcelaAVista` | `Documento` / `DocumentoFinanceiroBase` (+ outros módulos) | **E4** — `GeracaoParcelasService` |
| `GetValidacaoFormaPagamento` | `formapagamentomovlista` (MOD-05) e caixa da venda | **E5** (`VAL-E4-42`) |
| `GetValidacaoParcela`, `SetDadosParcelaDefault`, `SetarFormaCobrancaDefault`, `SetarCobrancaParcelaSelecionadas`, `SetContaBancariaParcelaDefault`, `UpdateDataVencimentoParcela`, `SetCobrancaParcela(IFormaCobranca)`, `AtualizarParcelaConta`, `AddParcelaLivre`, `SetInfoParcela(bool, …)`, `LimparCamposDefaultParcela`, `TotalMarcado`, `ParcelaCobrancaCheque`, `ValorInformado` | distribuição, contrato, frota, OS, CT-e, NFS-e, MDF-e, venda e telas desses processos | **Fora do MOD-05** (`VAL-E4-43`): cada módulo usa o serviço quando migrar; registradas para não ficarem órfãs |

---

## 4. Trigger `TRGFINDOCUMENTOPARCELA` (banco — `OP-E4-28`)

`FOR INSERT, UPDATE, DELETE`, ativa. Em parcela de documento **a receber** com entidade (`IDRECEBERPAGAR =
ENUMERADO('receber')`), atualiza a **estatística do cliente** (tipos 455, 456, 464, 959 — via
`ESTATISTICACLIENTEGET`, `ESTATISTICACLIENTECALCULO` e `ATUALIZAESTATISTICACLIENTE`, com os dias de tolerância do
parâmetro `DIASTOLERANCIAATRASOCLIENTE` da empresa): no `UPDATE`/`DELETE` retira os dados antigos (`deleted`), no
`INSERT`/`UPDATE` soma os novos (`inserted`). O novo sistema **não reimplementa** a regra: ela continua no banco.

**Ela lê `inserted`/`deleted` como se tivessem uma linha só** (`SELECT @documento = … FROM inserted`): um comando
que grave várias parcelas atualiza a estatística de **uma** delas. O legado (Gentle) grava uma parcela por
comando. Consequências para o EF Core (E4-T03/T07):

- a tabela tem trigger → o mapping precisa declarar `ToTable(t => t.HasTrigger("TRGFINDOCUMENTOPARCELA"))`,
  senão o `INSERT … OUTPUT` do EF falha no SQL Server;
- o EF agrupa inserts num único `MERGE` de várias linhas → **a estatística sairia errada** (`DÚVIDA-E4-6`).

---

## 5. Comportamentos do legado preservados (Regra 5 — não "consertar")

| # | Comportamento | Onde |
| :--- | :--- | :--- |
| Q1 | A trigger da parcela processa uma linha por comando (§4). | banco |
| Q2 | `FINDOCUMENTOPARCELA.IDGLOINDICEECONOMICO` existe (com FK) mas o legado **nunca grava** — a parcela usa o índice do documento. | `DocumentoParcela.cs` (sem `TableColumn`) |
| Q3 | `FINDOCUMENTOMOVTO.IDFINLIQUIDACAOESTORNO` nunca é gravada; a liquidação de origem está em `IDORIGEM` + `IDPROCESSOORIGEM`. | `DocumentoMovto.cs` |
| Q4 | `valorCarregado` nunca recebe valor (só é declarado e lido): a atualização da parcela soma **o valor inteiro** do movimento (`v = Valor − 0`). | `DocumentoMovto.cs:30, 116` |
| Q5 | Nomes trocados: `ItemFinanceiro` da parcela recebe o total **convertido** (`RetornarTotalItemFinanceiro(true)`), e `ItemFinanceiroConvertido` o total **sem conversão**. | `DocumentoMovto.cs:117-134` |
| Q6 | Movimento de outra filial (`IdFilialMovimento ≠ parcela.IdFilial`) **não é gravado** e não atualiza a parcela: o `ExecutarPersistir` só retorna. | `DocumentoMovto.cs:102-108` |
| Q7 | No estorno, `DataUltimaLiquidacao` só é zerada se a parcela **estava `Liquidado`**; estorno de parcela `LiquidadoParcial` mantém a data. | `DocumentoMovto.cs:146-147` |
| Q8 | `DocumentoParcela.Validate` **sai sem validar nada** se `ValidarVinculoCaixaBancoUsuario()` for falso (`VAL-E3-09`). | `DocumentoParcela.cs:255-256` |
| Q9 | Portador não informado não é erro: o `Validate` preenche o default (Receber → portador da `ClienteFilial`; senão parâmetro `PortadorPadrao`); só é erro se o default for 0. | `DocumentoParcela.cs:189-267` |
| Q10 | `GetCondicaoPagamentoValida` chama `ControleErro.TratarErro(e, true)`, que **relança** a exceção: o `return 0` depois do `catch` é inalcançável — condição indisponível é erro. | `ParcelaBaseLista.cs:655-672`, `geral/ControleErro.cs:165` |
| Q11 | `RecalcularValorParcela` com total digitado 0, condição sem `AlteraParcelas` e **não parcelada**: cada parcela recebe o valor parcelado **inteiro**; o `ArredondarParcela` corrige só uma parcela. | `ParcelaBaseLista.cs:749-753` |
| Q12 | `SetParcelasCondicaoPagto` com condição `AlteraParcelas` limpa a lista e **não gera** parcelas (o usuário digita). | `ParcelaBaseLista.cs:689` |
| Q13 | Os totais de itens do movimento usam critérios diferentes: `DoctoMovtoItemFinanceiroLista.Total` pela **natureza credora**; `RetornarTotalItemFinanceiro` e `TotalItensFinanceirosComissao` pela flag **`Desconto`**. | `DoctoMovtoItemFinanceiroLista.cs:50-111`, `DocumentoMovto.cs:178-204` |
| Q14 | `[E14]` `GeraInstrucaoBancoProtesto` testa `codigoBanco == 33 \|\| codigo == 353` (compara `codigo`, não o banco): o Santander 353 cai na exceção "não foi implementado a instrução de protesto". | `DocumentoParcela.cs:1714` |
| Q15 | `DocumentoParcelaListaLanguage` (itens 1–3) **não é usada** (o campo `dpll` nunca é lido) — regra órfã, não migra. | `DocumentoParcelaLista.cs:21` |
| Q16 | `ValorParceladoOriginal` devolve o próprio `Valor` da parcela (não o do documento) — é o divisor da `CALC-E4-10`. | `DocumentoParcela.cs:1379-1383` |
| Q17 | `DataCobranca` vazia recebe o vencimento ao gravar; trocar o vencimento só move a cobrança se a parcela **já está gravada** e **sem programação de cobrança**. | `DocumentoParcela.cs:235, 318-326` |
| Q18 | `[E14]` A cada gravação, as imagens da parcela são apagadas e, se houver código de barras, a imagem é regerada. | `DocumentoParcela.cs:241-246` |
| Q19 | `SetValorConvertido` grava 0 se o documento não carregar ou o `ValorParcelado` for 0 (o `finally` sempre atribui). | `DocumentoParcela.cs:273-290` |

---

## 6. Dúvidas

| ID | Dúvida | Proposta |
| :--- | :--- | :--- |
| **DÚVIDA-E4-6** | Trigger da parcela × lote do EF (§4): `INSERT` de várias parcelas num `MERGE` só atualizaria a estatística de uma. | Declarar `HasTrigger` e gravar as parcelas **uma por comando**: `MaxBatchSize(1)` no contexto de escrita do módulo, ou `SaveChanges` por parcela dentro da transação. Decidir no E4-T03/T07; teste de integração conferindo a estatística com 3 parcelas. **DECIDIDA (2026-12-24, usuário):** um `SaveChanges` por parcela dentro da transação do handler — E4-T07a. |
| **DÚVIDA-E4-7** | Q6: quem grava o movimento quando a liquidação é em outra filial? Provável: `LiquidacaoEstorno`/transação entre filiais (E6/E12). | Confirmar no E6-T01; até lá, o handler do E6 reproduz o `return` silencioso. |
| **DÚVIDA-E4-8** | Q4: o movimento é alterado depois de gravado? Se nunca, `valorCarregado = 0` é indiferente. | Confirmar no E6-T01; migrar como `v = Valor` (inclusão). |
| **DÚVIDA-E4-9** | Q2/Q3: mapear ou não `FINDOCUMENTOPARCELA.IDGLOINDICEECONOMICO` e `FINDOCUMENTOMOVTO.IDFINLIQUIDACAOESTORNO` (anuláveis, nunca gravadas pelo legado). | Não mapear (o EF ignora coluna nula fora do modelo) — fiel ao legado; registrar no mapping. **Resolvida (E4-T03, 2026-12-23): não mapear — decisão do usuário.** |
| **DÚVIDA-E4-10** | E4-T05c: ordem de `CondicaoPagamento.Parceladas` (`RetornarLista(typeof(CondicaoPagtoRegraParcelada), ..., "IdCondicaoPagamento")`, sem ordenação explícita). VAL-E1-15/22 usam `Parceladas[índice da parcela]`. | Adotado: ordem da chave `IDGLOCONDICAOPAGAMENTOREGRA` (a que o Gentle devolve sem `ORDER BY`). Confirmar com o legado em execução ou com a base de homologação. |
| **DÚVIDA-E4-12** | E4-T07a0: `CondicaoPagamento.RetornarVencimentoSemanal` (739-753) procura o dia da semana da condição com um laço; se a condição semanal não tiver `IDDIASEMANA` válido (nulo ou 0 — o banco de dev grava 0 nas não semanais), o laço do legado **nunca termina**. | No sistema novo lança `InvalidOperationException` com mensagem (não dá para reproduzir o travamento). Confirmar se o cadastro do MOD-02 impede condição semanal sem dia. |

---

## 7. Pendências / dependências cross-épico

- **E5:** `GetValidacaoFormaPagamento` (`VAL-E4-42`) com a forma de pagamento.
- **E6 (liquidação) / E7 (estorno):** donos de `OP-E4-23..25` e `CALC-E4-21..25`; o E4 entrega entidade e mapping
  de `DocumentoMovto` e `DoctoMovtoItemFinanceiro`. Devolução de venda (`AssimilarDevolucao`) fica com o faturamento.
- **E8:** `ValorRevertido` (reversão usa `DocumentoParcelaManutencao`).
- **E12:** `IdProgramacaoCobrancaUltimo` (programação de cobrança).
- **E14:** boleto, remessa, imagem e aprovação a pagar (`VAL-E4-34, 35, 37..41`, `OP-E4-26`).
- **MOD-02:** `CondicaoPagamento` (`GerarParcela`, `RetornarNovoVencimentoParcela`, `ValidarDisponibilidadeCondicao`,
  `GetValorParcelaTipoParcelada`) — porta; `ClienteFilial.IdPortador`; parâmetros `PortadorPadrao`, `ContaBancoPadrao`,
  `RequerAprovacaoLiquidarDoctoPagar`; `ValidarDataBloqueio`.
- **Golden:** tabelas vazias no dev → execução do legado no E4-T06 (`golden/CALC-E4-parc.md`).
