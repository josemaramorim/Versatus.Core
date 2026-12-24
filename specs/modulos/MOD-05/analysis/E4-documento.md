# Análise E4 — Documento financeiro (lado do documento)

> **Tarefa:** E4-T01 (`tipo: analysis`) · **Data:** 2026-12-23 · **Depende de:** E2-T07
> Alimenta `matriz-rtv.md#E4-documento` (`VAL-E4-01..26`) e `matriz-rot.md#E4-documento`
> (`OP-E4-01..16` + `CALC-E4-01..12` + máquina de estados da situação do documento).
> A E4-T02 (parcela) continua a numeração a partir de `VAL-E4-27` / `OP-E4-17` / `CALC-E4-13`.
> Colunas conferidas contra `legacy-schema/fin_columns.txt`. PKs, FKs, índices, triggers, CHECKs,
> defaults e contagem de linhas consultados no banco de dev (`localhost\SQLEXPRESS2008`, só
> leitura, 2026-12-23).

---

> **Correção da fonte (2026-12-24, E4-T07a2 — decisão do usuário):** `Documento.cs` e `DocumentoFinanceiroBase.cs`
> do repositório foram alterados pelo commit `93fae25` (chamadas ao Servidor.Strangler no lugar das leituras do banco).
> A referência destes dois arquivos passa a ser o **original do `projeto_tag_1906.rar`**. O que muda: `GetPortadorDefault`
> (a receber, portador do ClienteFilial; o parâmetro é a reserva), `CarregarCondicaoPagamentoDefault` (fornecedor /
> `GLOCLIENTEEMPRESA`), `ValidarEntidade` (sem a checagem "Entidade informada não existe na API principal." e com o
> texto `'Instiuição financeira'`) e `PermiteItemFinanceiroPadrao` — que no original é coerente: a DÚVIDA-E4-1 nasceu
> da edição do strangler, e a regra adotada coincide com o original.

## 0. Decisões do usuário (2026-12-23)

| # | Ponto | Decisão |
| :--- | :--- | :--- |
| D1 | O `spec.md §2.4` lista 13 classes no E4, mas o `tasks.md` só tinha análise de `Documento.cs` (T01) e `DocumentoParcela.cs` (T02); ~4.900 linhas ficavam sem análise (o V3 reprovaria). | **Dividir entre T01 e T02.** T01 = `Documento` + filhos do documento que ele orquestra: `DocumentoTributo`(+`Lista`), `DoctoItemFinanceiro`(+`Lista`), `DocumentoCartao`, `DocumentoComissionado`(+`Lista`), `DoctoCancelado`, `DoctoCanceladoParcela`(+`Lista`), `DocumentoManutencao`. T02 = `DocumentoParcela` + lado da parcela: `DocumentoParcelaLista`, `DocumentoParcelaManutencao`, `DocumentoParcelaImage`, `DocumentoMovto`, `DoctoMovtoItemFinanceiro`. `tasks.md` atualizado. |
| D2 | No E1/E2/E3 o gate `/analyze --epico` rodou ao fim da única tarefa `analysis`. | **Gate do E4 só ao fim da E4-T02**, com o épico inteiro. Esta tarefa entrega as seções `#E4-documento` sem veredito. |

---

## 1. Classes auditadas e destino

Herança: `Documento : DocumentoFinanceiroBase` (auditada no E1 — `VAL-E1-01..07`, `OP-E1-01..04, 07..09, 12`,
`CALC-E1-09`) `: ObjectGenerated : ObjetoNegocio`. Aqui só entra o que `Documento` **sobrescreve ou acrescenta**;
o que vem da base é referenciado pelo ID do E1, sem duplicar.

| Legado | Linhas | Tabela | Papel | Destino |
| :--- | :--- | :--- | :--- | :--- |
| `Documento` | 2803 | `FINDOCUMENTO` | Agregado-raiz: conta a pagar/receber/movimento de cartão; orquestra parcelas, tributos, itens financeiros, comissionados, cartão, rateio e cancelamento | `Domain/Documentos/Documento.cs` (POCO, herda `DocumentoFinanceiroBase` do E1-T02) + handlers `Application/Handlers/Documento/` (E4-T07) |
| `DocumentoTributo` | 405 | `FINDOCUMENTOTRIBUTO` | Tributo retido no documento (base, %, valor, classe) | POCO filho do agregado + regras no serviço do documento |
| `DocumentoTributoLista` | 103 | — | Lista; `Add` fixa a base = `Documento.Valor`; `Total` | `List<>` do agregado + `CALC-E4-01/04` |
| `DoctoItemFinanceiro` | 409 | `FINDOCTOITEMFINANCEIRO` | Item financeiro do documento (juros/multa/desconto/taxa) — herda `ItemFinanceiroBase` (E1) | POCO filho (herda `ItemFinanceiroBase` do E1-T02) + `CalculadoraItemFinanceiro` (E4-T06) |
| `DoctoItemFinanceiroLista` | 139 | — | Lista; total por parcela; sincroniza a taxa do cartão | `List<>` + `CALC-E4-11` + `OP-E4-15` |
| `DocumentoCartao` | 203 | `FINDOCUMENTOCARTAO` | Dados do movimento de cartão (1:1 com o documento) | POCO filho opcional (`Documento.Cartao?`) |
| `DocumentoComissionado` | 300 | `FINDOCUMENTOCOMISSIONADO` | Comissionado do documento a receber | POCO filho + porta de comissão (MOD-02) |
| `DocumentoComissionadoLista` | 85 | — | Lista; `TotalPercentual` | `List<>` |
| `DoctoCancelado` | 360 | `FINDOCTOCANCELADO` | Registro do cancelamento (motivo, data, usuário, origem geradora) | POCO (raiz própria — sequencial por filial) |
| `DoctoCanceladoParcela` | 173 | `FINDOCTOCANCELADOPARCELA` | Parcela cancelada (valor pendente cancelado) | POCO filho de `DoctoCancelado` |
| `DoctoCanceladoParcelaLista` | 72 | — | `AddDoctoCanceladoParcela` (valor = `ValorRateioCancelado` da parcela) | `List<>` |
| `DocumentoManutencao` | 490 | `FINDOCUMENTO` (mesma tabela) | Escrita parcial do documento (número, cedente, histórico, valores, situação) + regravação do rateio | **Não vira POCO**: é a mesma linha de `FINDOCUMENTO` → operação no handler (`OP-E4-12`) |

**Fora desta análise:** a tela `FDocumento` (e `FDocumentoManutencao`, `FCancelaDocumentoFinanceiro`) — camada de
UI auditada no `spec-generator` do **E4-T09** (como no E3-T07, que gerou `VAL-E3-22..26`). Lista de parcelas,
geração de parcelas pela condição e situação da parcela — **E4-T02**.

---

## 2. Mapa coluna → propriedade (73 colunas, 7 tabelas)

Nulidade e tipo de `fin_columns.txt`. As 7 tabelas estão **vazias** no banco de dev (0 linhas) e não têm
trigger, CHECK nem default — as regras de banco são só NOT NULL, PK, FK e um índice UNIQUE.

### 2.1 `FINDOCUMENTO` (32) → `Documento`

PK `(IDFINDOCUMENTO, IDGLOFILIAL)`; sequencial por filial (`AutoSequencial("IdDocumento", Filial)`). Índices não
únicos em filial, emissão, entidade, número, receber/pagar, processo origem, origem. **Não há UNIQUE em
`NUMERODOCUMENTO`** — a duplicidade é regra de código (`VAL-E1-06`).

| Coluna | Tipo | Nulo | Propriedade | Observação |
| :--- | :--- | :--- | :--- | :--- |
| `IDFINDOCUMENTO` | int | NO | `IdDocumento` | sequencial da filial |
| `IDGLOFILIAL` | int | NO | `IdFilial` | FK `GLOFILIAL` |
| `IDGLOTIPODOCUMENTO` | int | NO | `IdTipoDocumento` | FK `GLOTIPODOCUMENTO` |
| `NUMERODOCUMENTO` | varchar(50) | YES | `NumeroDocumento` | obrigatório se o tipo não é sequencial (`VAL-E4-02`); gerado se sequencial (`OP-E4-01`) |
| `IDGLOOPERACAO` | int | NO | `IdOperacao` | FK `GLOOPERACAO` |
| `IDSITUACAO` | int | NO | `IdSituacao` | `SituacaoDocumento` (83/85/221/281), FK `GLOTIPOENUMERADO` |
| `IDGLOCONDICAOPAGAMENTO` | int | NO | `IdCondicaoPagamento` | FK; **não existe condição 0** → documento sem condição não grava (o legado zera a condição em memória — `OP-E4-06`) |
| `IDGLOINDICEECONOMICO` | int | NO | `IdIndiceEconomico` | FK `GLOINDICEECONOMICO` |
| `DATAEMISSAO` | datetime | NO | `DataEmissao` | data de bloqueio (`VAL-E4-01`) |
| `DATAINCLUSAO` | datetime | NO | `DataInclusao` | base (E1) |
| `VALOR` | numeric(23,8) | NO | `Valor` | |
| `VALORLIQUIDADO` | numeric(23,8) | YES | `ValorLiquidado` | escrito por liquidação (E6) |
| `VALORREVERTIDO` | numeric(23,8) | YES | `ValorRevertido` | escrito por reversão (E8) |
| `VALORPARCELADO` | numeric(23,8) | YES | `ValorParcelado` | **calculado e gravado** (`CALC-E4-01`) — sem setter no legado |
| `IDGLOENTIDADE` | int | NO | `IdEntidade` | FK `GLOENTIDADE` |
| `IDRECEBERPAGAR` | int | NO | `PagarReceber` | `PagarReceberTipo` (172/173/1192) |
| `IDGLOINDICECONVERSAO` | int | NO | `IdIndiceConversao` | FK `GLOINDICEECONOMICO` |
| `VALORCONVERTIDO` | numeric(23,8) | YES | `ValorConvertido` | calculado na base (`CALC-E1-09`), só leitura |
| `IDPROCESSOORIGEM` | int | YES | `IdProcessoOrigem` | `ProcessoOrigem` (Documento = 133); base `ObjectGenerated` |
| `IDORIGEM` | int | YES | `IdOrigem` | idem |
| `HISTORICO` | text | YES | `Historico` | gerado por histórico padrão (`OP-E4-01`) |
| `VALORCANCELADO` | numeric(23,8) | YES | `ValorCancelado` | escrito pelo cancelamento (`OP-E4-10`) |
| `IDGLOUSUARIOLIBERACAO` | int | YES | `IdUsuarioLiberacao` | FK `GLOUSUARIO` (RN-05-015) |
| `DATALIBERACAO` | datetime | YES | `DataLiberacao` | |
| `HORALIBERACAO` | datetime | YES | `HoraLiberacao` | |
| `DOCUMENTOLIBERADO` | smallint | NO | `DocumentoLiberado` | `bool` (smallint→bool) |
| `NUMEROCEDENTE` | varchar(20) | YES | `NumeroCedente` | |
| `IDGLOUSUARIOINCLUSAO` | int | YES | `IdUsuarioInclusao` | |
| `IDGLOUSUARIOALTERACAO` | int | YES | `IdUsuarioAlteracao` | preenchido **também na inclusão** (`OP-E4-01`) |
| `DATAALTERACAO` | datetime | NO | `DataAlteracao` | idem — por isso pode ser NOT NULL |
| `HORAINCLUSAO` | datetime | NO | `HoraInclusao` | |
| `HORAALTERACAO` | datetime | NO | `HoraAlteracao` | |

### 2.2 `FINDOCUMENTOTRIBUTO` (7) → `DocumentoTributo`

PK `(IDFINDOCUMENTO, IDGLOFILIAL, IDGLOTRIBUTO)` — **a PK impede tributo repetido** (o método
`ValidarPerfilUnico` com a mensagem existe, mas nunca é chamado — `VAL-E4-18`). FK `GLOTRIBUTO`,
`FINCLASSE (IDFINCLASSE, IDGLOFILIAL)`, `FINDOCUMENTO`.

| Coluna | Tipo | Nulo | Propriedade |
| :--- | :--- | :--- | :--- |
| `IDFINDOCUMENTO` | int | NO | `IdDocumento` |
| `IDGLOFILIAL` | int | NO | `IdFilial` |
| `IDGLOTRIBUTO` | int | NO | `IdTributo` |
| `IDFINCLASSE` | int | YES | `IdClasse` |
| `BASECALCULO` | numeric(23,8) | NO | `BaseCalculo` |
| `PERCENTUAL` | numeric(12,8) | NO | `Percentual` (derivado com 2 casas quando vem do valor — `CALC-E4-04`) |
| `VALOR` | numeric(23,8) | NO | `Valor` |

### 2.3 `FINDOCTOITEMFINANCEIRO` (9) → `DoctoItemFinanceiro`

PK `(IDFINDOCTOITEMFINANCEIRO, IDGLOFILIAL)`, sequencial por filial. **UNIQUE `IDX_FINDOCTOITEMFINANCEIRO01
(IDGLOFILIAL, IDFINDOCUMENTO, IDFINITEMFINANCEIRO)`** = versão de banco de `VAL-E4-19`. FKs `FINDOCUMENTO`,
`FINITEMFINANCEIRO`, `GLOTIPOENUMERADO` (aplicar, aplicação).

| Coluna | Tipo | Nulo | Propriedade |
| :--- | :--- | :--- | :--- |
| `IDFINDOCTOITEMFINANCEIRO` | int | NO | `IdDoctoItemFinanceiro` |
| `IDGLOFILIAL` | int | NO | `IdFilial` |
| `IDFINDOCUMENTO` | int | NO | `IdDocumento` |
| `IDFINITEMFINANCEIRO` | int | NO | `IdItemFinanceiro` |
| `IDAPLICAR` | int | NO | `IdAplicar` (`ItemFinanceiroAplicar`) |
| `IDAPLICACAO` | int | NO | `IdAplicacao` (`ItemFinanceiroAplicacao`) |
| `DIAS` | int | YES | `Dias` |
| `VALOR` | numeric(23,8) | NO | `Valor` |
| `APLICARCOMISSAO` | smallint | YES | `AplicarComissao` (`bool?`) |

`DocumentoParcela` (lookup em memória, sem coluna) é usado só no cálculo — não persiste.

### 2.4 `FINDOCUMENTOCARTAO` (6) → `DocumentoCartao`

PK `(IDFINDOCUMENTO, IDGLOFILIAL)` — 1:1 com o documento; o parâmetro `IdDocumentoCartao` do construtor legado
**não tem coluna** (ignorado). FKs `FINDOCUMENTO`, `GLOBANDEIRACARTAO`, `GLOTIPOENUMERADO` (tipo).

| Coluna | Tipo | Nulo | Propriedade |
| :--- | :--- | :--- | :--- |
| `IDFINDOCUMENTO` | int | NO | `IdDocumento` |
| `IDGLOFILIAL` | int | NO | `IdFilial` |
| `IDGLOBANDEIRACARTAO` | int | NO | `IdBandeiraCartao` |
| `NUMEROAUTORIZACAO` | varchar(20) | YES | `NumeroAutorizacao` |
| `IDTIPOCARTAO` | int | NO | `TipoCartao` (563/564) |
| `TAXA` | numeric(23,8) | YES | `Taxa` |

### 2.5 `FINDOCUMENTOCOMISSIONADO` (4) → `DocumentoComissionado`

PK `(IDFINDOCUMENTO, IDGLOCOMISSIONADO, IDGLOFILIAL)` — a PK impede comissionado repetido (e o setter também —
`VAL-E4-23`). FK `GLOCOMISSIONADO (IDGLOCOMISSIONADO, IDGLOFILIAL)`, `FINDOCUMENTO`.

| Coluna | Tipo | Nulo | Propriedade |
| :--- | :--- | :--- | :--- |
| `IDFINDOCUMENTO` | int | NO | `IdDocumento` |
| `IDGLOCOMISSIONADO` | int | NO | `IdComissionado` |
| `IDGLOFILIAL` | int | NO | `IdFilial` |
| `PERCENTUAL` | numeric(8,4) | YES | `Percentual` |

`SaldoComissaoReversao` = controle em memória (reversão — E8), sem coluna.

### 2.6 `FINDOCTOCANCELADO` (10) → `DoctoCancelado`

PK `(IDFINDOCTOCANCELADO, IDGLOFILIAL)`, sequencial por filial. FKs `FINDOCUMENTO`, `GLOUSUARIO`,
`GLOTIPOENUMERADO` (processo origem). **Todas as colunas NOT NULL** — inclusive `IDORIGEM`/`IDPROCESSOORIGEM`
(base `ObjectGenerator`: sem origem geradora, grava a própria — `IdProcessoOrigemGerador` =
`CancelamentoDocumentoFinanceiro`; confirmar o valor gravado no E4-T07 — `DÚVIDA-E4-3`).

| Coluna | Tipo | Nulo | Propriedade |
| :--- | :--- | :--- | :--- |
| `IDFINDOCTOCANCELADO` | int | NO | `IdDoctoCancelado` |
| `IDGLOFILIAL` | int | NO | `IdFilial` |
| `IDFINDOCUMENTO` | int | NO | `IdDocumento` |
| `IDGLOUSUARIO` | int | NO | `IdUsuario` (usuário logado — `OP-E4-10`) |
| `DATAMOVIMENTO` | datetime | NO | `DataMovto` |
| `MOTIVO` | text | NO | `Motivo` |
| `HORAINCLUSAO` | datetime | NO | `HoraInclusao` |
| `DATAINCLUSAO` | datetime | NO | `DataInclusao` |
| `IDORIGEM` | int | NO | `IdOrigem` |
| `IDPROCESSOORIGEM` | int | NO | `IdProcessoOrigem` |

### 2.7 `FINDOCTOCANCELADOPARCELA` (5) → `DoctoCanceladoParcela`

PK `(IDFINDOCTOCANCELADOPARCELA, IDGLOFILIAL)`, sequencial por filial. FKs `FINDOCTOCANCELADO` e
`FINDOCUMENTOPARCELA (IDGLOFILIAL, IDFINDOCUMENTOPARCELA)` — **filial em 1º** na FK da parcela (a PK da parcela
tem filial em 1º — E4-T02).

| Coluna | Tipo | Nulo | Propriedade |
| :--- | :--- | :--- | :--- |
| `IDFINDOCTOCANCELADOPARCELA` | int | NO | `IdDoctoCanceladoParcela` |
| `IDGLOFILIAL` | int | NO | `IdFilial` |
| `IDFINDOCTOCANCELADO` | int | NO | `IdDoctoCancelado` |
| `IDFINDOCUMENTOPARCELA` | int | NO | `IdDocumentoParcela` |
| `VALORPENDENTE` | numeric(23,8) | YES | `ValorPendente` |

---

## 3. Comportamento — resumo por classe

| Classe | Validações | Operações | Cálculos |
| :--- | :--- | :--- | :--- |
| `Documento` | `VAL-E4-01..14` (+ base `VAL-E1-01..07`) | `OP-E4-01..11, 14, 16` | `CALC-E4-01..03, 05..09, 12` |
| `DocumentoTributo`(+`Lista`) | `VAL-E4-15..18` | `OP-E4-04` (gatilho) | `CALC-E4-04` |
| `DoctoItemFinanceiro`(+`Lista`) | `VAL-E4-19` (+ base `VAL-E1-11/12`) | `OP-E4-15` | `CALC-E4-10, 11` (+ base `CALC-E1-01..06, 10`) |
| `DocumentoCartao` | `VAL-E4-20` | parte do `OP-E4-01` | — |
| `DocumentoComissionado`(+`Lista`) | `VAL-E4-21..24` | parte do `OP-E4-02`; `OP-E4-13` | — |
| `DoctoCancelado`(+`Parcela`, `Lista`) | — | parte do `OP-E4-10` | parte da `CALC-E4-09` |
| `DocumentoManutencao` | (rateio: `OP-E1-03`) | `OP-E4-12` | — |
| `Documento.RemoverDocumento` (estático) | `VAL-E4-25, 26` (mensagem de retorno, não erro); `VAL-E4-44` (erro reembrulhado no estorno com cartão — acrescentada no gate) | `OP-E4-11` | — |

**Ordem do `Validate` do documento** (o legado para no 1º erro; preservar a ordem no `Result`):
`ValidarEntidade` (`VAL-E1-02..05`) → `base.Validate` (`VAL-E1-01, 06, 07` e as da base) → data de bloqueio
(`VAL-E4-01`) → `Parcelas.ValidateItems` (**E4-T02**) → número obrigatório (`VAL-E4-02`) → % de comissionados
(`VAL-E4-03`) → `CalcularValorConvertido` (`OP-E1-09`) → `ValidarNumeroDocumento` (`VAL-E1-06`) → cartão
(`VAL-E4-04..09`, **uma única mensagem** que junta os erros).

---

## 4. Dependências cross-módulo (portas, como a D4 do E2)

Nada abaixo existe no código novo hoje (`grep` em `src/`, 2026-12-23). Cada item vira porta em
`Application/Ports/` com implementação real quando o dono migrar; até lá, a mesma política do E2 —
**implementação pendente que recusa** a operação com mensagem explícita, ou adapter SQL só-leitura quando
for consulta simples (decidir por item no E4-T07).

| Dependência legada | Onde | Dono | Uso |
| :--- | :--- | :--- | :--- |
| `AcessoGlobalFactory.ValidarDataBloqueio` | `Documento.Validate` | MOD-02 | `VAL-E4-01` (mensagem vem do AcessoGlobal) |
| `TipoDocumento.Sequencial` / `GerarProximoSequencial` | `Validate`, `OnBeforeExecutarPersistir` | MOD-02 (`GLOTIPODOCUMENTO`) | `VAL-E4-02`, número automático |
| `HistoricoPadrao.GerarHistorico` | `OnBeforeExecutarPersistir` | MOD-02 | histórico do documento |
| Parâmetro `RequerLiberacaoDoctoPagar` + `IUsuario.RequerLiberacao` | `OnBeforeExecutarPersistir` | MOD-02 | liberação automática (RN-05-015) |
| Parâmetro `AcaoPadraoDoctoFinanceiro` | `SetDefaultAcao` | MOD-02 | `OP-E4-14` |
| `ICalculoComissao` (`acesso.global/View/CalculoComissao.cs`) + `IVendaComissao` | persistir, excluir, cancelar, `ComissaoFechada` | MOD-02 (comissão) | `OP-E4-01, 02, 10, 13`, `VAL-E4-24` |
| `ConfiguracaoTributo.RetornarVigencia` + `ITributo` | `DocumentoTributo.ValidarTributo` | MOD-02 / tributos | alíquota padrão do tributo |
| `IClienteConsulta` (comissionado padrão) e cliente via Strangler (`cliente/{id}`, item financeiro padrão) | carga de defaults | MOD-02 | `OP-E4-07, 08` |
| `RateioMovto` / `RegraRateio` / `FinanceiroUtil.GerarMovimentoRateio` | rateio do documento e do cancelamento | **MOD-02 — CLR-01** (pré-requisito do E5) | `OP-E4-01, 03, 10, 12`, `CALC-E4-05..07` |
| `IOperacaoPagarReceber.Tributos`, `IOperacaoMovimentoCartao.ItemFinanceiro`, `IOperacaoReceber.HistoricoComissaoCancela` | defaults da operação | MOD-02 (operação) | `OP-E4-05, 09`, histórico da comissão cancelada |
| `IRegraCartao` (dia de lançamento, dias úteis, taxa) + `Feriado.DiaUtil` | `Assimilar(ILiquidacaoEstornoFormaPagto)` | MOD-02 / E5 (forma de pagamento) | `CALC-E4-08` |

---

## 5. Comportamentos do legado preservados (Regra 5 — não "consertar")

| # | Comportamento | Onde |
| :--- | :--- | :--- |
| Q1 | A liberação automática usa o parâmetro **`RequerLiberacaoDoctoPagar`**, mas **não testa `PagarReceber`**: com o parâmetro ligado e usuário sem `RequerLiberacao`, documento **a receber** também sai liberado. | `Documento.cs:165-176` |
| Q2 | A auditoria de **alteração** (usuário/data/hora) é gravada também na **inclusão** — por isso `DATAALTERACAO`/`HORAALTERACAO` são NOT NULL. | `Documento.cs:186-188` |
| Q3 | `ValidarOperacao` **limpa os itens financeiros** já carregados antes de validar; a validação de itens × operação (`VAL-E4-14`) só tem efeito quando a lista ainda não estava em memória (documento persistido carregado do banco). | `Documento.cs:782-794` |
| Q4 | `ValidaDocumentoCartao`: com taxa > 0 e nenhum item financeiro, **sempre** dá erro — inclusive quando o item da operação existe e tem cálculo `%-` (a mensagem diz "NÃO foi possível carregar o item…"). O item deveria ter sido carregado pela operação (`OP-E4-09`). | `Documento.cs:216-235` |
| Q5 | O percentual de rateio de cada parcela divide por **`Valor`** (bruto), não por `ValorParcelado` — com tributos retidos, a soma dos percentuais fica abaixo de 100. Com 1 parcela, 100 fixo. | `Documento.cs:994` |
| Q6 | `RetornarSituacaoDocumento`: sem liquidação **e** sem reversão → `Aberto`, **mesmo com valor cancelado** (o cancelamento parcial mantém `Aberto`). `Cancelado` nunca é recalculado (é terminal). A comparação com `ValorParcelado` aceita igualdade com 8 **ou** 2 casas. | `Documento.cs:2546-2567` |
| Q7 | No cancelamento, a parcela com algo liquidado vira **`Liquidado`** (não `Cancelado`); o documento `Aberto` vira `Cancelado` só se o pendente zerar, `LiquidadoParcial` vira `Liquidado` só se o pendente zerar. | `Documento.cs:2630-2650` |
| Q8 | `RemoverDocumento` devolve **mensagem** (não lança) quando o documento não está `Aberto` — o chamador decide. O texto tem o erro de digitação **"Dococumento"** (manter). | `Documento.cs:2086-2101` |
| Q9 | Tributo repetido: a mensagem "Este tributo já foi informado." existe no método `ValidarPerfilUnico`, que **ninguém chama**; quem barra é a PK. | `documentotributo.cs:122-133` |
| Q10 | As mensagens `LanguageManager` 5 ("A ação não pode ser alterada por haver comissionado(s) com movimento fechado.") e 6 ("O tipo de documento para o movimento de cartão não pode ter sequencial automático.") de `Documento` e a 1 de `DocumentoTributo` ("Tributo incompatível com o documento") **não são usadas** — regra órfã, não migra (Regra 7.2). | `Documento.cs:2798-2799`, `documentotributo.cs:398` |
| Q11 | Na geração do documento do cartão (`Assimilar(ILiquidacaoEstornoFormaPagto)`), o `DiaLancamento` da regra é somado **de forma acumulada** a cada parcela, e a última parcela absorve a diferença de arredondamento. | `Documento.cs:2326-2352` |

---

## 6. Dúvidas

| ID | Dúvida | Proposta |
| :--- | :--- | :--- |
| **DÚVIDA-E4-1** | `Documento.PermiteItemFinanceiroPadrao` (684-704) está **sintaticamente quebrado** no snapshot: depois do fim do método há um `catch { } return false; }` solto, sobra da edição do Strangler (commit `93fae25`, 2026-06-12). As duas cópias do snapshot (`Versatus.Net8/projeto_tag_1906` e `../projeto_tag_1906`) são iguais; o corpo original não está no git. | Migrar a **intenção legível**: `true` se `PagarReceber == Receber`, `IdEntidade != 0` e o cliente tem `ItemFinanceiroPadrao` ligado (coluna `GLOCLIENTE.ITEMFINANCEIROPADRAO` — `acesso.global/Cliente.cs:631`); erro de leitura → `false`. Confirmar com o usuário no E4-T07. **Resolvida (2026-12-23): proposta aceita pelo usuário — migrar na E4-T05b.** |
| **DÚVIDA-E4-2** | Tributo repetido (Q9): no novo sistema a PK geraria `DbUpdateException` (infra), o que fere o Result Pattern. | Validar antes de gravar com a **mensagem que já existe** no legado ("Este tributo já foi informado."), em vez de deixar o banco recusar. Decidir no E4-T07. **Resolvida (2026-12-23): validar antes de gravar — decisão do usuário (VAL-E4-18, E4-T05a).** |
| **DÚVIDA-E4-3** | `FINDOCTOCANCELADO.IDORIGEM/IDPROCESSOORIGEM` são NOT NULL; quando o cancelamento vem da tela (sem `IGeneratorDataSource`), o valor gravado depende de `ObjectGenerator` (base do framework). | Conferir em `ObjectGenerator.OnBeforeExecutarPersistir` no E4-T07 (provável: a própria origem — `IdDoctoCancelado` + `CancelamentoDocumentoFinanceiro`). **RESOLVIDA (2026-12-24):** `ObjectGenerator.IdOrigem/IdProcessoOrigem` (ObjetoNegocio.cs:2483-2508) devolvem a origem do próprio gerador quando não há `DadosOrigemGerador` — pela tela grava `IDORIGEM = IdDoctoCancelado` e `IDPROCESSOORIGEM = 644` (`CancelamentoDocumentoFinanceiro`). |
| **DÚVIDA-E4-5** | `FINDOCUMENTO.IDGLOCONDICAOPAGAMENTO` é NOT NULL com FK e **não existe** `GLOCONDICAOPAGAMENTO` id 0 no banco de dev; o legado zera a condição em memória (`OP-E4-06`) quando não há data de emissão ou a condição é inválida. Gravar nesse estado falharia na FK. | Manter o comportamento em memória; no handler de persistência, condição 0 recusa com mensagem (`Result`) em vez de deixar a FK estourar. Confirmar no E4-T07 se o legado tem base com condição 0. **DECIDIDA (2026-12-24, usuário):** recusar com mensagem (`Result`) antes de chegar à FK — E4-T07a. |
| **DÚVIDA-E4-4** | `RemoverDocumentoContrato` (2137) não tem chamador no snapshot; `RemoverDocumento` só é usado pelo estorno do cartão. | Migrar `RemoverDocumento` como parte do estorno (E7); `RemoverDocumentoContrato` fica para quando o módulo de contratos migrar (não entra no E4). |
| **DÚVIDA-E4-11** | E4-T06 (CALC-E4-09): na transição da situação do documento cancelado (2647-2650) o legado testa `dm.ValorPendente`, que é `this.Documento.ValorPendente` do `DocumentoManutencao` (`documento.GetObjeto` — documento **recarregado**, possivelmente do cache, com o `ValorCancelado` ainda antigo, porque `dm.Persist` vem depois). Se for o valor antigo, um documento aberto só vira `Cancelado` se já estivesse com pendente 0. | `CalculoDocumentoFinanceiro.SituacaoAposCancelamento` recebe o pendente por parâmetro; a E4-T07 decide qual passar — proposta: o pendente **depois** do cancelamento (o que a regra pretende), confirmando com o legado em execução. **DECIDIDA (2026-12-24, usuário):** usar o pendente **depois** do cancelamento — E4-T07b; divergência possível, a confirmar com o legado em execução. |

---

## 7. Pendências / dependências cross-épico

- **E4-T02:** `DocumentoParcelaLista` (`SetParcelasCondicaoPagto`, `RecalcularValorParcela`,
  `GetCondicaoPagamentoValida`, `ParcelaMovto`, `ValidateItems`, `SetPortadorParcela`, `SetCobrancaParcela`,
  `AddParcela`), `DocumentoParcela.ValorPendente`/`ValorRateioCancelado`/`ValorParceladoOriginal` e
  `DocumentoParcelaManutencao` (usada pelo cancelamento — `OP-E4-10`).
- **Geração do documento por outros processos** (`Assimilar` × 7 — `OP-E4-16`): Reversão (E8), estorno com
  cartão (E7 — `LiquidacaoEstornoFormaPagto`), e módulos fora do MOD-05 (frota, distribuição, CT-e, NFS-e,
  contrato). No E4 só se define o ponto de entrada; cada dono implementa ao migrar.
- **Golden:** as tabelas do documento estão vazias no banco de dev → os golden vêm da **execução do legado**
  (padrão do E2/E3, `DÚVIDA-R3`), no E4-T06 — fichas em `golden/CALC-E4-doc.md`.
