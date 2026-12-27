# Análise E5-T01a — Movimento financeiro, formas de pagamento e saldo do caixa/banco

> **Tarefa:** E5-T01a (`legacy-validation-audit` + `legacy-operation-audit` + `legacy-calc-parity`) · **Data:** 2026-12-25 ·
> **Depende de:** E4-T10.
> Alimenta `matriz-rtv.md#E5-movimento` (`VAL-E5-01..50`), `matriz-rot.md#E5-movimento` (`OP-E5-01..24`,
> `CALC-E5-01..11`) e `golden/CALC-E5-mov.md`.
> Colunas conferidas contra `legacy-schema/fin_columns.txt` e o banco de dev (`INFORMATION_SCHEMA`, só leitura,
> 2026-12-25). Todos os arquivos legados citados têm **0 commits** no repositório (o snapshot está íntegro; a
> regra do `.rar` vale só para `Documento.cs` e `DocumentoFinanceiroBase.cs`). Os arquivos do snapshot perderam
> os acentos (`U+FFFD`); os textos das mensagens abaixo têm a acentuação restaurada.
> Fora desta análise: item financeiro, aplicação e rateio (`E5-T01b`) e as operações montadas pelas telas —
> transferência entre contas, conciliação em lote, lançamento manual e recálculo (`E5-T01c`).

## 0. Decisões do usuário (2026-12-25)

| # | Decisão |
| :--- | :--- |
| D1 | A análise do E5 é dividida em **T01a** (movimento, formas, saldo), **T01b** (item financeiro, aplicação, rateio) e **T01c** (operações das telas). O gate `/analyze MOD-05 --epico E5` roda só ao fim da última. |
| D2 | **Rateio (CLR-01):** as regras de rateio são analisadas normalmente; na implementação seguem a política do E4 — porta pendente que só recusa quando a regra se aplica, até o MOD-02 migrar `RateioMovto`. O bloqueio da E5-T02 sai do `tasks.md`. |
| D3 | **Telas:** as regras que garantem a operação (tipos de conta por ação, histórico obrigatório, uma transação para os 2 movimentos) viram `VAL`/`OP` no servidor (E5-T01c). O que é só de tela vai para uma tarefa de frontend no fim do E5. |
| D4 | **Saldo do caixa/banco:** o `SaldoCaixaHelper` fica no MOD-05, dentro do E5 (análise aqui, paridade na E5-T05, handlers na E5-T06), reproduzindo o mecanismo do legado. Não mexe no MOD-02. |

## 1. Classes auditadas e destino

| Legado | Linhas | Tabela | Papel | Destino |
| :--- | ---: | :--- | :--- | :--- |
| `gestao.financeira/MovimentoFinanceiro.cs` | 2136 | `FINMOVIMENTO` | Movimento do caixa/banco (`ObjectGenerator`, sequencial por filial) | entidade + serviço + handlers E5 |
| `gestao.financeira/MovimentoFinanceiroUpdate.cs` | 109 | `FINMOVIMENTO` | Atualização só do `DOCUMENTO` | método do serviço de movimento (OP-E5-08) |
| `gestao.financeira/MovtoFinanceiroChequeEmitido.cs` | 67 | `FINMOVIMENTO` | `MovtoFinanceiroCheque : MovimentoFinanceiro` — exclusão sempre permitida | especialização (OP-E5-09); cheques no **E9** |
| `gestao.financeira/formapagamentomov.cs` | 507 | — (transitória) | Forma de pagamento de uma operação (liquidação, distribuição, devolução, PDV) | modelo de forma + serviço de formas |
| `gestao.financeira/formapagamentomovlista.cs` | 480 | — | Lista de formas + `ValidarFormaPagamento` / `ValidarTroco` | serviço de formas (consumido pelo **E6**) |
| `FormaMovInfo` (+ `Abatimento`, `Cartao`, `ChequeCliente`, `ChequeEmpresa`, `Crediario`, `Credito`, `Deposito`, `Dinheiro`, `Financeira`, `Outros`, `Pix`) | 146 + 1.576 | — | Dados por tipo de forma (caixa, conta, cheques, cartão, disponível) | um tipo por forma, no serviço de formas |
| `FormaMovInfoLanguage` / `FormaPagamentoMovLanguage` | 31 / 20 | — | Textos | mensagens |
| `gestao.financeira/TrocoDinheiro.cs` | 117 | — | Troco em dinheiro de uma liquidação | serviço de formas (CALC-E5-09) |
| `acesso.global/Saldo/SaldoManager.cs` | 362 | — | Fila de saldos por transação, gravada no commit | motor de saldo do E5 (D4) |
| `acesso.global/Saldo/SaldoTransacao.cs` · `SaldoItem.cs` · `SaldoHelperBase.cs` | 409 · 302 · 435 | — | Acumulação e `UPDATE/INSERT` genéricos de saldo | motor de saldo do E5 |
| `acesso.global/Saldo/Helpers/SaldoCaixaHelper.cs` | 1225 | `FINCAIXABANCO`, `FINCONTABANCARIA`, `FINSALDOCAIXABANCO` | Saldo do caixa/banco a partir do movimento + recálculo | motor de saldo do E5 |

O `SaldoRateioHelper` (1041) e as classes de item financeiro, aplicação e rateio ficam na **E5-T01b**.

## 2. Mapa coluna → propriedade (`FINMOVIMENTO`, 31 colunas, 0 linhas no banco de dev)

PK `(IDFINMOVIMENTO, IDGLOFILIAL)`; índices `IDX_FINMOVIMENTO01/02`; 13 FKs; nenhuma tabela filha aponta para ela.
`IDORIGEM`/`IDPROCESSOORIGEM` vêm do `ObjectGenerator` (com origem própria: o próprio movimento, processo
`CaixaBanco`). As 29 demais têm `TableColumn` em `MovimentoFinanceiro.cs` (linhas 951–1429).

| Coluna | Tipo / nulo / default | Propriedade legada | Observação |
| :--- | :--- | :--- | :--- |
| `IDFINMOVIMENTO` | int NO | `IdMovimentoFinanceiro` | sequencial `SequencialTipo.Filial` (`GeradorSequencialService`) |
| `IDGLOFILIAL` | int NO | `IdFilial` | |
| `IDFINCAIXABANCO` | int NO | `IdCaixaBanco` | setter limpa a operação se o tipo não bate (OP-E5-05) |
| `IDGLOOPERACAO` | int NO | `IdOperacao` | setter valida o tipo e carrega o complemento (OP-E5-05) |
| `DATAMOVIMENTO` | datetime NO | `DataMovimento` | |
| `HISTORICO` | text YES | `Historico` | histórico padrão aplicado no `OnBefore` |
| `IDNATUREZA` | int NO | `IdNatureza` | `Credora = 30`, `Devedora = 31` |
| `VALOR` | numeric(23,8) NO, default `ZERO` | `Valor` | `< 0` → VAL-E5-17 |
| `DATAINCLUSAO` / `HORAINCLUSAO` / `IDGLOUSUARIOINCLUSAO` | datetime / datetime / int YES | idem | preenchidos só na inclusão |
| `DATACONCILIACAO` | datetime YES | `DataConciliacao` | `NULL` ao desconciliar |
| `CONCILIADO` | smallint NO, default `FALSO` | `Conciliado` | inicia com `OperacaoBanco.LancaConciliado` |
| `EXTRATOAUTOMATICO` | smallint NO, default `FALSO` | `ExtratoAutomatico` | sem regra no servidor |
| `IDPROCESSOORIGEM` / `IDORIGEM` | int YES | `IdProcessoOrigem` / `IdOrigem` | `ObjectGenerator` |
| `IDFINDOMINIOPERIODO` | int YES | `IdDominioPeriodo` | período do domínio (E2) |
| `IDSITUACAO` | int NO, default 288 | `IdSituacao` | `Normal = 288`, `Cancelado = 289` |
| `IDGLOENTIDADE` | int YES | `IdEntidade` | limpo quando `LancaMovtoEntidade` muda |
| `DATAEFETIVACAOCONCILIACAO` / `HORAEFETIVACAOCONCILIACAO` / `IDGLOUSUARIOEFETIVACAOCONCILIACAO` | YES | idem | preenchidos ao conciliar |
| `DATADESCONCILIACAO` / `HORADESCONCILIACAO` / `IDGLOUSUARIODESCONCILIACAO` | YES | idem | preenchidos ao desconciliar |
| `DOCUMENTO` | varchar(50) YES | `Documento` | única coluna do `MovimentoFinanceiroUpdate` |
| `LANCAMOVTOENTIDADE` | smallint NO, default `FALSO` | `LancaMovtoEntidade` | |
| `IDNATUREZAMOVTOENTIDADE` | int YES | `IdNaturezaEntidade` | |
| `IDTIPOENTIDADE` | int YES | `TipoEntidade` | |
| `IDORIGEMTRANSACAO` / `IDPROCESSOORIGEMTRANSACAO` | int YES | idem | `TransacaoFilial` bloqueia a exclusão (VAL-E5-23) |

**Trigger** `TRGFINMOVIMENTOSALDOCAIXABANCO` (INSERT/UPDATE/DELETE, com variáveis escalares → trata **uma linha por
comando**, como a da parcela no E4): em UPDATE/DELETE, ou quando a situação é 289, chama
`FINSALDOCAIXABANCOCONFERIDO`, que zera `CONFERIDO` de `FINSALDOCAIXABANCO` nas datas ≥ a data do movimento e
recua `FINCAIXABANCO.ULTIMADATACONFERIDA` para `data − 1` quando ela era ≥ a data (OP-E5-14).

**Tabelas de saldo** (já mapeadas no E3): `FINCAIXABANCO.SALDO` numeric(23,8) e `ULTIMADATACONFERIDA`;
`FINCONTABANCARIA.CREDITOPENDENTE / DEBITOPENDENTE / CHEQUEPENDENTE` numeric(23,8); `FINSALDOCAIXABANCO`
(PK `IDFINCAIXABANCO, IDGLOFILIAL, DATASALDO`; `SALDOANTERIOR`, `TOTALDEBITO`, `TOTALCREDITO`, `CONFERIDO`,
`SALDOANTERIORCONCILIADO`, `TOTALDEBITOCONCILIADO`, `TOTALCREDITOCONCILIADO`). No banco de dev:
`FINSALDOCAIXABANCO` vazia; 3 caixas/bancos, nenhum com saldo.

As formas de pagamento **não têm tabela**: são objetos transitórios que os processos donos (liquidação **E6**,
distribuição de forma, devolução de venda, PDV, `PeriodoFormaPagto` do **E2**) transformam em movimentos,
cheques ou documentos.

## 3. Comportamento por classe

### 3.1 `MovimentoFinanceiro` — validação (`Validate`, 528-571)

Ordem exata (cada passo lança e interrompe):

1. `ValidarVinculoCaixaBancoUsuario` → `CaixaBanco.ValidarControleCaixaBanco` (**VAL-E3-09**, consumida).
2. `ValidarDominioPeriodo` (só com período `Aberto` **e** origem `CaixaBanco`): `ValidarCaixaPeriodo`
   (**VAL-E3-10**, consumida) → banco termina aqui → caixa exige a forma `Dinheiro` cadastrada (VAL-E5-02) →
   salvo transferência para **cofre** (`PermiteValidarPeriodoCaixa`), o caixa do movimento deve ser o caixa do
   período logado (VAL-E5-03).
3. `base.Validate()` → `ValidarRateio` só com origem `CaixaBanco` (OP-E1-03 · VAL-E5-20).
4. Caixa/banco e operação informados (VAL-E5-04, 05).
5. Só no movimento **novo**: data de bloqueio `"movimento"` (VAL-E5-06) e caixa conferido (VAL-E5-07).
6. Tipo da operação = tipo da conta (`Caixa`/`Banco`) (VAL-E5-08).
7. `ValidarLancamentoBancario` (só banco): cheque só pela origem `MovimentoChequeEmitido` (VAL-E5-09);
   conta corrente × operação de investimento (VAL-E5-10); conta investimento × operação comum (VAL-E5-11);
   conta investimento não gera movimento de entidade (VAL-E5-12).
8. `ValidarMovtoEntidade` (só com `LancaMovtoEntidade`): tipo, natureza, entidade e tipo configurado para a
   entidade (VAL-E5-13..16).

Setters que validam: `Valor < 0` (VAL-E5-17); `IdNatureza`/`IdNaturezaEntidade` com o parâmetro
`ValidarNaturezaMovtoEntidade` (VAL-E5-18); `IdOperacao` → `ValidarOperacao` (VAL-E5-19).

### 3.2 `MovimentoFinanceiro` — valores padrão e complemento

- `AmbienteAssimilado`: movimento novo com o parâmetro `SugerirDataAtual` → `DataMovimento` = data do sistema.
- `IdCaixaBanco` → `LimparOperacao`: se a operação já informada não é do tipo da nova conta, zera a operação.
- `IdOperacao` → `CarregarComplementoOperacao`: `Conciliado = OperacaoBanco.LancaConciliado`; histórico padrão
  da operação (só origem `CaixaBanco`); `IdNatureza` da operação; `LancaMovtoEntidade`, `TipoEntidade` e
  `IdNaturezaEntidade` da operação; regra de rateio da operação (`RegraRateio.GerarRateio` — D2).
- `LancaMovtoEntidade` → limpa a entidade.
- `OnBeforeExecutarPersistir`: sempre `HistoricoPadrao.GerarHistorico` (porta do E4); novo → data, hora e usuário
  de inclusão e, se já entra conciliado, data, hora e usuário de efetivação e `DataConciliacao = DataMovimento`
  se vazia.

### 3.3 `MovimentoFinanceiro` — persistência e exclusão

Gravar (`ExecutarPersistir`): base (INSERT/UPDATE + rateio, `PermiteGerarRateio`: novo, ou origem própria com
histórico alterado, ou `RateioMovto.PermitePersistirRateio`) → `PersistirDominioPeriodo` (novo, período aberto,
origem `CaixaBanco`, conta caixa → `PeriodoFormaPagto.PersistirDominioPeriodoFormaPagto` do **E2**) → saldo
(`ValidarControleSaldo` + `SaldoManager.AdicionarSaldo`) → movimento de entidade → adiantamento → limpa as
marcas de "carregado" (OP-E5-01/02).

Excluir (`ExecutarExcluir`): `ValidarExclusaoMovtoFinanceiro` (VAL-E5-21..25) → movimento de entidade →
adiantamento → saldo (`SubtrairSaldo` com `valorCarregado = 0`) → base (OP-E5-03).

Conciliar (`PersistirConciliacao`): ver OP-E5-04.

### 3.4 Saldo do caixa/banco (`SaldoManager` + `SaldoCaixaHelper`)

O movimento não grava o saldo direto: `SaldoManager.AdicionarSaldo/SubtrairSaldo` enfileira itens na
`SaldoTransacao` da transação corrente, somando (`Arredondar(…, 8)`) os itens com a mesma chave
(`"{tipo};{filial};{caixa}"` + data), e grava tudo no evento `Committing` da transação. Quais itens entram
depende das marcas calculadas em `ValidarControleSaldo` (CALC-E5-03) — ver OP-E5-10..12 e CALC-E5-04..07.

O recálculo completo (`ExecutarRecalculoSaldoFinanceiro`) zera e reconstrói os três saldos a partir dos
movimentos (OP-E5-13 · CALC-E5-08).

### 3.5 Formas de pagamento

- `FormaPagamentoMov.IdFormaPagamento` (setter): não pode mudar depois de gravada (VAL-E5-28); forma repetida na
  lista é recusada, salvo cartão e depósito (VAL-E5-27); o evento `ValidarTipoForma` do processo dono recusa a
  forma (VAL-E5-29); zera o valor e recria o objeto de dados da forma (`IniciarFormaInfo`, OP-E5-19).
- `FormaTipo` sem forma informada = `ParcelamentoProprio`.
- `Valor`: passa por `FormaMovInfo.DefinirValor`, que limita ao disponível quando a forma controla disponível
  (crédito, abatimento — CALC-E5-11); `SetFormaPagamento(…, zerar)` zera o valor de cheque para forçar a
  digitação dos cheques.
- Dados por tipo (OP-E5-20..24): caixa do dinheiro, conta do depósito e do PIX, cheques, cartão (débito = 1
  parcela), crédito (saldo da entidade), abatimento (pendente do documento).
- `FormaPagamentoMovLista.ValidarFormaPagamento(liquidacao)` e `ValidarTroco()`: VAL-E5-32..49, com o texto de
  linha `"**** Lin {n}:  Forma pagamento: {id} - {desc}       Erro(s):\r\n{erros}\r\n\r\n"`.
- `TrocoDinheiro`: exige a forma `Dinheiro` cadastrada (VAL-E5-30); valor do troco = CALC-E5-09.
- `VAL-E4-42` (`ParcelaBaseLista.GetValidacaoFormaPagamento`) é chamada pela tela `FDetalheFormaPagto` (detalhe da
  forma parcelamento próprio) e pelo fechamento de venda do faturamento → entra no serviço de formas (VAL-E5-50).

## 4. Dependências cross-módulo (portas)

| Dependência | Dono | Uso no E5 | Política |
| :--- | :--- | :--- | :--- |
| `CaixaBanco.ValidarControleCaixaBanco` / `ValidarCaixaPeriodo` | E3 (já migrado) | VAL-E5-01 e o domínio das formas | reuso direto |
| `PeriodosAbertos` (status, caixa do período logado) | E2 (já migrado) | VAL-E5-03, 24, 25, formas | reuso direto |
| `PeriodoFormaPagto.PersistirDominioPeriodoFormaPagto` | E2 (já migrado) | OP-E5-15 | reuso direto |
| `IGeradorMovimentoPeriodo` (lançamento do domínio gera 2 movimentos — OP-E2-10) | porta do E2 sem implementação | OP-E5-16 | **o E5 implementa** |
| `ValidarDataBloqueio` / `HistoricoPadrao.GerarHistorico` | MOD-02 (portas do E4) | VAL-E5-06, OP-E5-06 | reuso das portas do E4 |
| `Operacao.ValidarTipoOperacao`, `OperacaoBanco` (`Cheque`, `ContaInvestimento`, `LancaConciliado`) | MOD-02 | VAL-E5-08..11, 19 | leitura (adapter SQL, como no E4) |
| `RateioMovto` / `RegraRateio` | MOD-02 (CLR-01) | VAL-E5-20, OP-E5-01/02/05 | **porta pendente** (D2) |
| `EntidadeMovimento` | `acesso.global/EntidadeMovimento.cs` (MOD-02, saldo da entidade) | OP-E5-17 | **porta pendente**: recusa só com `LancaMovtoEntidade` |
| Adiantamento | **E10** | OP-E5-18 | porta pendente até o E10: recusa só com operação de adiantamento |
| Saldo da entidade (`RetornarEntidadeSaldo`) | MOD-02 | disponível da forma `Credito` (OP-E5-24) | leitura |
| Regra de cartão (`RegraCartao.GetPercentualTaxa`), `FormaPagamentoFilial` | E3 / MOD-02 | VAL-E5-37..42 | leitura |
| Cheques (`Cheque`, talão) | **E9** | formas de cheque | leitura; gravação no E9 |

## 5. Comportamentos preservados (Regra 5)

| # | Comportamento | Onde |
| :--- | :--- | :--- |
| Q1 | Em movimento **sem** transferência, `RetornarMensagemTransferencia` devolve `"{IdUsuario}."`: a mensagem fica *"A operação informada deve ser do tipo 'Caixa' 15."* (o id do usuário no lugar do texto da transferência). | VAL-E5-08 |
| Q2 | `ValidarControleSaldo` só marca recálculo quando `ValorCalculoSaldo > 0`: **reduzir** o valor de um movimento já gravado não atualiza o saldo. | CALC-E5-03 |
| Q3 | `ValidarControleSaldo` com `ValorCalculoSaldo == 0` e alguma marca ligada zera `valorCarregado`, para que o saldo use o valor cheio (conciliação sem alterar valor). | CALC-E5-03 |
| Q4 | Data de bloqueio e caixa conferido só são validados no movimento **novo**; na alteração, não. | VAL-E5-06, 07 |
| Q5 | `GetValorDb` grava o `double` com `ToString()` trocando `,` por `.`: valores muito pequenos podem sair em notação científica (`1E-05`). | CALC-E5-07 · DÚVIDA-E5-4 |
| Q6 | O PIX resolve a conta com `IDTIPOCONTA = 176` fixo no SQL. | OP-E5-22 |
| Q7 | Os textos 10, 11 e 12 de `FormaMovInfoLanguage` não são usados (órfãos). | — |
| Q8 | O tipo de forma de uma forma não informada é `ParcelamentoProprio`. | §3.5 |
| Q9 | Cartão de débito força 1 parcela no setter do tipo. | OP-E5-23 |
| Q27 | Desconciliar um movimento sem `DataConciliacaoAnterior` (só a tela de conciliação preenche esse campo, `PersistirConciliacao`:2039) gera o item de conciliação com a data `DateTime.MinValue`. O novo devolve a mesma data; ao gravar, o legado falha (o `datetime` do SQL não aceita essa data); o novo **recusa com mensagem** antes de gravar (decisão do usuário, 2026-12-27 — E5-T06c). | CALC-E5-04 (golden `desconciliar_sem_data_anterior`) |
| Q28 | No item `Caixa` (`FINCAIXABANCO.SALDO`), `CalcularValores` não olha a situação: um movimento cancelado soma com o sinal da natureza, enquanto o saldo diário (`SaldoCaixa`) inverte o sinal. | CALC-E5-04 (golden `credora_cancelado`) |
| Q29 | No recálculo, um caixa do tipo Caixa com movimento conciliado soma o valor duas vezes no `FINCAIXABANCO.SALDO`: a linha não conciliada e a conciliada do `UNION ALL`. | CALC-E5-08 (golden `caixa_conciliado_conta_duas_vezes`) |
| Q30 | No recálculo a partir de uma data, os pendentes de um caixa com saldo persistido partem de Σ(`TOTALCREDITO − TOTALCREDITOCONCILIADO`) e Σ(`TOTALDEBITO − TOTALDEBITOCONCILIADO`) das linhas anteriores à data, não dos movimentos. | CALC-E5-08 (golden `banco_com_persistido`) |
| Q31 | Uma alteração de valor que arredonda a 0 (por exemplo, de 100 para 100,004) não marca o saldo, como a redução (Q2). | CALC-E5-03 (golden `aumento_meio_centavo`) |
| Q32 | O troco calculado fica **negativo** quando o troco já informado nas outras formas passa da diferença entre as formas e o total (`Arredondar(v − trocoLista.Total, 2)` sem piso). | CALC-E5-09 (golden `troco_maior_que_diferenca`) |
| Q38 | No recálculo, uma coluna de saldo `NULL` em `FINSALDOCAIXABANCO` (as seis colunas numéricas aceitam `NULL`) faz `GetSaldosPersistidos` devolver `NULL` e o `Convert.ToDouble` derruba o recálculo inteiro. O novo para com o mesmo erro (`InvalidCastException`) e desfaz a transação. Na gravação do dia a dia, `col = col + v` mantém o `NULL` — o mesmo SQL do legado. | E5-T06a (`SaldoCaixaBancoGravacao`) |
| Q39 | Sem linha em `FINCAIXABANCO` ou `FINCONTABANCARIA` para o caixa do movimento (impossível com a FK do movimento), o legado gravaria uma linha de `FINSALDOCAIXABANCO` e repetiria o `UPDATE` sem fim. O novo para com erro de infraestrutura (`InvalidOperationException`). | E5-T06a (`SaldoCaixaBancoPersistencia`) |

## 6. Dúvidas

- **DÚVIDA-E5-1 (`ValidarTroco`, depósito):** a condição está invertida — `if (String.IsNullOrEmpty(msgCaixa)) return "{0}\r\n"`.
  Com o banco válido, a linha devolve `"\r\n"` (texto não vazio = erro). Com o banco inválido, a mensagem do
  período é descartada. Decidir na E5-T04 se reproduz ou corrige.
- **DÚVIDA-E5-2 (`ValidarTroco`, erros por linha):** os erros por linha só aparecem quando o **total do troco é
  zero**; com total > 0, `ValidarTroco` devolve `null` mesmo com linhas inválidas (cheque de não cliente, caixa
  ausente). Decidir na E5-T04, junto com a DÚVIDA-E5-1.
- **DÚVIDA-E5-3 (Q2):** **Decidida (usuário, 2026-12-26): reproduzir o legado; o golden da E5-T05a prova.** **Provado (E5-T05a):** golden `CALC-E5-03` (`alteracao_reducao_q2`, `alteracao_reducao_conciliado_q2`) — nenhuma marca, e sem marca o movimento não gera item de saldo.  confirmar com o legado em execução que reduzir o valor de um movimento gravado deixa o
  saldo desatualizado; o golden da E5-T05 deve cobrir o caso.
- **DÚVIDA-E5-4 (Q5):** **Decidida (usuário, 2026-12-26): o novo grava por parâmetro SQL (sem notação científica); o golden registra o texto do legado.** **Provado (E5-T05a):** golden `CALC-E5-07` — em pt-BR o legado escreve `SALDO = SALDO + 1E-05`; o teste lê esse texto como número e confere que é o mesmo valor que o novo acumula.  confirmar se `double.ToString()` produz notação científica no ambiente do legado
  (cultura pt-BR) para valores abaixo de 1E-4; o novo grava `decimal` parametrizado.
- **DÚVIDA-E5-5 (trigger):** como no E4, a trigger trata uma linha por comando — cada movimento deve ser gravado
  num comando próprio (decisão já tomada no E4-T07 para a parcela; **confirmada para o movimento** pelo usuário em 2026-12-27 — E5-T06b).

## 7. Pendências

- **E5-T01b:** `ItemFinanceiro(+Base)`, `ItemFinanceiroOperacao(+Lista)`, `AplicacaoItemFin*`,
  `ContraPartidaRateioDoctoFinanceiro`, `ManutencaoRateioFinanceiro`, `MovtoFinanceiroRateio`, `SaldoRateioHelper`;
  e as `VAL-E1-11` (item financeiro × operação) e `OP-E1-05` (integração do rateio) atribuídas ao E5.
- **E5-T01c:** `FTransferenciaContas` (8 ações), `FConciliacaoBancaria` (lote + data de bloqueio
  `"conciliação"`), `FMovimentoCaixaBanco` (lançamento manual, confirmação de `ValidarValorMovto`,
  `EditarCaixaBancoDominioPeriodo`) e `FRecalculoSaldoFinanceiro`.
- **E6:** `VAL-E1-08..10` (`OperacaoDocumentoBase`, liquidação) continuam com o E6; o E5 só entrega o serviço
  de formas que a liquidação consome.
- **Distribuição de formas (fora do MOD-05):** a cópia de uma forma já distribuída (`Assimilar(IDistFormaPagto)` e os
  construtores `FormaMovInfo*(IDistFormaPagto)`, que vêm da distribuição de formas da venda/OS do faturamento) fica para o
  módulo que migrar a distribuição (decisão do usuário, 2026-12-26). A E5-T04c1 faz só a montagem pelo cadastro; os modelos
  já têm os campos que a cópia preenche (parcelas, bandeira, autorização, instituição, cheques, conta do PIX).
- **Caminhos que lançam exceção no legado (E5-T04c1):** sem a linha da forma na filial (`FormaPagamentoFilial` nulo), a
  montagem do cartão, do PIX e do depósito com `ReceberDadosFilial` lança `NullReferenceException`; o Info do cheque sem
  banco também lança. O novo segue sem o dado (instituição nula, conta 0, descrição do banco vazia). No banco de dev só os
  cartões têm `RECEBERDADOSFILIAL = 1`, e os dois têm a linha na filial 1.
