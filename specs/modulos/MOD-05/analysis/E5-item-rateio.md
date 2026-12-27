# Análise E5-T01b — Item financeiro, aplicação do item e rateio do movimento

> **Tarefa:** E5-T01b (`legacy-validation-audit` + `legacy-operation-audit` + `legacy-calc-parity`) · **Data:** 2026-12-25 ·
> **Depende de:** E5-T01a.
> Alimenta `matriz-rtv.md#E5-item-rateio` (`VAL-E5-51..62`), `matriz-rot.md#E5-item-rateio` (`OP-E5-25..38`,
> `CALC-E5-12..23`) e `golden/CALC-E5-rateio.md`.
> Colunas conferidas contra o banco de dev (`INFORMATION_SCHEMA`, só leitura, 2026-12-25). Todos os arquivos
> legados citados têm **0 commits** no repositório (snapshot íntegro). Os arquivos do snapshot perderam os acentos
> (`U+FFFD`); os textos das mensagens abaixo têm a acentuação restaurada.
> Fora desta análise: as operações montadas pelas telas (`E5-T01c`). `ItemFinanceiroBase` já foi auditada no E1
> (`analysis/E1-bases.md` §2.3 — `VAL-E1-11/12`, `CALC-E1-01..06`) e é só referenciada aqui.

## 0. Decisões do usuário (2026-12-25)

Valem as decisões D1–D4 de `analysis/E5-movimento.md`. As que mais pesam aqui:

- **D2 (rateio, CLR-01):** `MovtoFinanceiroRateio`, `ManutencaoRateioFinanceiro` e `ContraPartidaRateioDoctoFinanceiro`
  herdam classes do MOD-02 (`RateioMovtoItem`, `ManutencaoRateio`) que ainda não foram migradas. As regras são
  analisadas por completo; na implementação ficam atrás da porta de rateio pendente, que só recusa quando a regra
  se aplica.
- **D4 (motor de saldo no MOD-05):** o `SaldoRateioHelper` usa o mesmo motor `Saldo/*` do `SaldoCaixaHelper`. A
  análise fica aqui; a proposta de quando implementá-lo está na DÚVIDA-E5-8.

## 1. Classes auditadas e destino

| Legado | Linhas | Tabela | Papel | Destino |
| :--- | ---: | :--- | :--- | :--- |
| `gestao.financeira/ItemFinanceiro.cs` | 529 | `FINITEMFINANCEIRO` | Cadastro do item financeiro (global, sequencial `IdItemFinanceiro`), herda `ItemFinanceiroBase` | entidade + serviço de cadastro (E5-T02..T04) |
| `gestao.financeira/ItemFinanceiroBase.cs` | 456 | — | Base comum (cálculo, valor, dias) — **auditada no E1** | `ItemFinanceiroBase` do E1 (referência) |
| `gestao.financeira/ItemFinanceiroOperacao.cs` | 428 | `FINITEMFINANCEIROOPERACAO` | Operações em que o item vale, por filial | entidade filha do item |
| `gestao.financeira/ItemFinanceiroOperacaoLista.cs` | 58 | — | Lista das operações do item | coleção da entidade |
| `gestao.financeira/aplicacaoitemfin.cs` | 434 | — (transitória) | Item financeiro aplicado a uma parcela numa liquidação | modelo de aplicação (consumido pelo **E6**) |
| `gestao.financeira/aplicacaoitemfinlista.cs` | 346 | — | Lista dos itens aplicados a uma parcela + totais | serviço de aplicação (E6) |
| `gestao.financeira/aplicacaoitemfingeral.cs` | 290 | — | Um item agrupado em todas as parcelas da liquidação | serviço de aplicação (E6) |
| `gestao.financeira/aplicacaoitemfingerallista.cs` | 214 | — | Lista dos itens agrupados | serviço de aplicação (E6) |
| `gestao.financeira/AplicacaoItemFinReversao.cs` | 144 | — | Subclasse com evento de mudança de valor | sem consumidor (DÚVIDA-E5-7); reversão no **E8** |
| `gestao.financeira/ContraPartidaRateioDoctoFinanceiro.cs` | 296 | — | Contrapartida do rateio na liquidação com cartão | **E6/E7**, atrás da porta de rateio (D2) |
| `gestao.financeira/ManutencaoRateioFinanceiro.cs` | 408 | `GLOMANUTENCAORATEIO` | Lançamento manual de rateio financeiro (herda `ManutencaoRateio`, MOD-02) | porta de rateio pendente (D2) |
| `gestao.financeira/MovtoFinanceiroRateio.cs` | 384 | `FINMOVIMENTORATEIO` | Item de rateio do movimento (herda `RateioMovtoItem`, MOD-02) + saldo do rateio | porta de rateio pendente (D2) + motor de saldo |
| `acesso.global/Saldo/Helpers/SaldoRateioHelper.cs` | 1041 | `FINSALDORATEIO` + saldo de `FINCLASSE`, `GLOCENTROCUSTO`, `GLOPROJETO` | Saldo do rateio por classe / centro de custo / projeto + recálculo | motor de saldo do E5 (DÚVIDA-E5-8) |
| Telas `FItemFinanceiro` (720) · `FMovimentoRateioFinanceiro` (116) | — | — | Cadastro do item (avisos não bloqueantes) · cadastro da manutenção de rateio | **E5-T09** (frontend) / E5-T01c |

## 2. Mapa coluna → propriedade (banco de dev, 2026-12-25)

### 2.1 `FINITEMFINANCEIRO` (6 linhas)

| Coluna | Tipo / nulo / default | Propriedade legada | Observação |
| :--- | :--- | :--- | :--- |
| `IDFINITEMFINANCEIRO` | int NOT NULL | `IdItemFinanceiro` | `AutoSequencial("IdItemFinanceiro")`, **global** (sem filial) |
| `DESCRICAO` | varchar(100) NOT NULL | `Descricao` | |
| `IDAPLICAR` | int NOT NULL | `IdAplicar` (`ItemFinanceiroAplicar` 247/248/249) | `NaoAplicar` zera `Dias` (Q15) |
| `IDAPLICACAO` | int NOT NULL | `IdAplicacao` (`ItemFinanceiroAplicacao` 251/252) | |
| `IDNATUREZA` | int NOT NULL | `IdNatureza` (30 Credora / 31 Devedora) | |
| `IDCALCULO` | int NOT NULL | `IdCalculo` (`CalculoItemFinanceiro` 239..257) | |
| `IDGLOINDICEECONOMICO` | int NULL | `IdIndiceEconomico` | |
| `IDGLOOPERACAO` | int NULL | `IdOperacao` | |
| `DIAS` | int NULL | `Dias` | |
| `VALOR` | numeric(23,8) NULL, default 0 | `Valor` | faixa 0..100 nos cálculos percentuais (VAL-E5-54) |
| `PADRAO` | smallint NOT NULL, default falso | `Padrao` | |
| `ATIVO` | smallint NOT NULL, default verdadeiro | `Ativo` | construtor liga `ativo = true` |
| `COMPOSTO` | smallint NOT NULL, default falso | `Composto` | |
| `CONSIDERADIASCALCULO` | smallint NOT NULL, default falso | `ConsideraDiasCalculo` | |
| `APLICARCOMISSAO` | smallint NULL, default falso | `AplicarComissao` | |
| `IDGLOUSUARIOINCLUSAO` · `DATAINCLUSAO` · `HORAINCLUSAO` | NULL | auditoria de inclusão | `OnBeforeExecutarPersistir` (OP-E5-25) |
| `IDGLOUSUARIOALTERACAO` · `DATAALTERACAO` · `HORAALTERACAO` | NULL | auditoria de alteração | idem |

### 2.2 `FINITEMFINANCEIROOPERACAO` (18 linhas)

| Coluna | Tipo / nulo | Propriedade legada | Observação |
| :--- | :--- | :--- | :--- |
| `IDFINITEMFINANCEIRO` | int NOT NULL | `IdItemFinanceiro` | PK composta com filial e operação |
| `IDGLOFILIAL` | int NOT NULL | `IdFilial` | da filial do ambiente |
| `IDGLOOPERACAO` | int NOT NULL | `IdOperacao` | não muda depois de salvo (VAL-E5-57) |
| `IDFINCLASSE` | int NULL | `IdClasse` | obrigatória com `UsaClasse` (VAL-E5-55); passa por `ValidacaoSinteticoAnalitico.RetornarValorValido` (MOD-02) |
| `IDGLOHISTORICOPADRAO` | int NULL | `IdHistoricoPadrao` | |
| auditoria (6 colunas) | NULL | inclusão / alteração | `OnBeforeExecutarPersistir` |

### 2.3 `FINMOVIMENTORATEIO` (0 linhas)

| Coluna | Tipo / nulo / default | Propriedade legada (`RateioMovtoItem`, MOD-02) |
| :--- | :--- | :--- |
| `IDFINMOVIMENTORATEIO` | int NOT NULL | `IdRateioMovtoItem` — `AutoSequencial(..., SequencialTipo.Filial)`, nome `"MovimentoRateio"` |
| `IDGLOFILIAL` | int NOT NULL | `IdFilial` |
| `IDFINCLASSE` · `IDGLOCENTROCUSTO` · `IDGLOPROJETOS` | int NULL | dimensões do rateio |
| `IDNATUREZA` | int NULL | natureza (definida no `Assimilar`, OP-E5-35) |
| `IDTIPOREGIME` | int NULL | regime 185 Econômico / 186 Financeiro |
| `DATAMOVIMENTO` | NULL | data do movimento de origem |
| `HISTORICO` | text | histórico por classe (`SetHistorico`) |
| `VALOR` | numeric(23,8) NOT NULL, default 0 | valor do item |
| `PERCENTUAL` | NULL, default 0 | percentual do item |
| `IDPROCESSOORIGEM` · `IDORIGEM` | NULL · NOT NULL | origem do rateio |
| `IDSITUACAO` | int NOT NULL | 288 Normal / 289 |
| `IDGLOUSUARIOINCLUSAO` (NULL) · `DATAINCLUSAO` · `HORAINCLUSAO` (NOT NULL) | | auditoria de inclusão |

Sem trigger. O mapeamento fino das propriedades da base `RateioMovtoItem` vem com a migração do rateio no MOD-02 (CLR-01).

### 2.4 `GLOMANUTENCAORATEIO` (0 linhas)

| Coluna | Tipo / nulo | Propriedade legada |
| :--- | :--- | :--- |
| `IDGLOMANUTENCAORATEIO` | int NOT NULL | `IdManutencaoRateio` (`AutoSequencial`) |
| `IDGLOFILIAL` | int NOT NULL | `IdFilial` |
| `IDTIPOMANUTENCAORATEIO` | int NOT NULL | `TipoManutencao` = `Financeiro` |
| `IDNATUREZA` | int NOT NULL | natureza (default `Credora`) |
| `IDTIPOREGIME` | int NULL | regime (default `Econômico`) |
| `DATAMANUTENCAO` | NOT NULL | `DataManutencao` |
| `VALOR` | NOT NULL, default 0 | `Valor` |
| `HISTORICO` | text NOT NULL | `Historico` |
| auditoria de inclusão e alteração (6 colunas) | NOT NULL | `ExecutarPersistir`: inclusão só no novo, alteração **sempre** |

`FINSALDORATEIO` (0 linhas) já está mapeada desde o E3 (entidade `SaldoRateio`).

## 3. Comportamento por classe

### 3.1 `ItemFinanceiro` — cadastro

- **Validação (`Validate`, 82-109):** primeiro `base.Validate()` (regras do E1). Depois, nesta ordem, cada uma
  interrompe: com `Valor == 0`, `Padrao` marcado → VAL-E5-51; com `Valor == 0` e cálculo diferente de
  `Somar`/`Subtrair` → VAL-E5-52; cálculo `Somar`/`Subtrair` com aplicação `ValorCalculado` → VAL-E5-53. Os `{0}` e
  `{1}` são os rótulos dos enums (`GetLabelEnum`).
- **Setters:** `Valor` recusa fora de 0..100 nos cálculos percentuais (VAL-E5-54); `IdAplicar = NaoAplicar` zera
  `Dias` (Q15).
- **Persistência (OP-E5-25):** `OnBeforeExecutarPersistir` grava a auditoria de inclusão no novo e a de alteração
  no persistido; a lista `ItensOperacao` é gravada junto. `Desconto` = cálculo em {Subtrair, MultiplicarDiminuir,
  DividirSubtrair, PercentualSubtrair}. `CalcularItem` delega à base (CALC-E1-01..06).
- **Tela (`FItemFinanceiro.EmitirAviso`, 635-670):** três avisos **não bloqueantes**, acumulados numa mensagem só:
  - Somar/Subtrair, não padrão e valor 0: *"Para o tipo de cálculo '{0}', é aconselhável informar o valor."*
  - cálculo de soma (Somar, DividirSomar, MultiplicarSomar, PercentualSomar) com natureza Devedora: *"Para o tipo de
    cálculo '{0}', é aconselhável que a natureza seja CREDORA."*
  - cálculo de subtração (Subtrair, DividirSubtrair, MultiplicarDiminuir, PercentualSubtrair) com natureza Credora:
    *"Para o tipo de cálculo '{0}', é aconselhável que a natureza seja DEVEDORA."*

  → VAL-E5-62, só frontend (E5-T09).

### 3.2 `ItemFinanceiroOperacao` (+ lista)

- `Validate` (70-77): com `UsaClasse` ligado e sem classe → VAL-E5-55.
- Setter `IdOperacao` (160-180): persistido → VAL-E5-57; senão `ValidarOperacaoUnica` (104-113) → VAL-E5-56.
- `IdClasse` passa por `ValidacaoSinteticoAnalitico.RetornarValorValido` (regra do MOD-02 sobre classe sintética ×
  analítica): reproduzir via a porta de classe que o E3 já usa.
- Auditoria de inclusão/alteração em `OnBeforeExecutarPersistir` (OP-E5-27).
- É essa lista que alimenta `VAL-E1-11` (item com operações vinculadas só vale para elas). No documento, a regra já
  foi implementada no E4 (`DocumentoPersistencia.MsgItemOperacao`: *"O Item Financeiro {0} não é válido para a
  Operação {1}"*), mas **sem um `[Fact]` com o ID `VAL-E1-11`**. Esse teste fica na E5-T04, no validador do item que
  o documento (E4) e a liquidação (E6) usam.

### 3.3 `AplicacaoItemFin` e listas — aplicação na liquidação (consumidas pelo E6)

- **Carga (setter `IdItemFinanceiro`, OP-E5-28):** persistido → VAL-E5-59; item repetido na parcela → VAL-E5-58;
  senão copia do cadastro `IdAplicar`, `IdAplicacao`, `Dias`, `Valor`, `AplicarComissao`.
- **Base de cálculo (CALC-E5-12):** `ValorParcelado` com Somar/Subtrair → percentual do valor liquidado sobre o
  valor parcelado original do documento; senão o valor liquidado.
- **Cálculo (CALC-E5-13):** só quando `RecalcularItem` (valor digitado pelo usuário não é recalculado — Q14) e quando
  o item se aplica entre vencimento e liquidação.
- **Sinal (CALC-E5-14):** `ValorItem` devolve o valor absoluto; ao digitar, desconto positivo vira negativo, o
  percentual é zerado e o item passa a "alterado".
- **Lista da parcela:** `RetornarTotais` (CALC-E5-15), `TotalItensFinanceiros` (CALC-E5-16); `Add` em documento a
  pagar desliga `AplicarComissao` (Q16); `ReverItensAplicados` (OP-E5-30) move os itens que deixam de se aplicar
  para `ItensNaoAplicados` e de volta.
- **Item geral (`AplicacaoItemFinGeral`):** `Valor` = soma dos itens das parcelas; `AplicarValorItem` distribui a
  diferença proporcionalmente (CALC-E5-17); item repetido → VAL-E5-60; item persistido → VAL-E5-61. A lista geral
  soma a comissão (CALC-E5-18), espalha o item em todas as seleções que não o têm e reconstrói os itens (OP-E5-31).
- **`AplicacaoItemFinReversao`:** só acrescenta o evento `AoAlterarValorItemFinanceiro` e guarda `valorAnterior`; o
  texto *"Não é permitido alterar o Item Financeiro."* (lang1) não é usado. Só aparece na fábrica
  (`GestaoFinanceiraFactory:154`) — DÚVIDA-E5-7.

### 3.4 `ManutencaoRateioFinanceiro` (OP-E5-32)

Defaults: manutenção `Financeiro`, natureza `Credora`, regime `Econômico`. `ExecutarPersistir`: auditoria de inclusão
só no novo e de alteração sempre; depois a persistência da base `ManutencaoRateio` (MOD-02). Rateio de origem
`MovimentoRateio`, valor = `Valor`, regra de origem (`IdManutencaoRateio`, `DataManutencao`), validação dos itens por
valor. Chave de retorno: `IdManutencaoRateio`, `TipoManutencao = Financeiro`, `IdFilial`. **D2:** porta pendente.

### 3.5 `MovtoFinanceiroRateio` (OP-E5-33..35)

- **Persistir (62-72):** sai sem gravar se `!PermitePersistirRateio` (origem do movimento ou do cheque recebido
  diferente da origem do rateio; sem rateio → grava); `SetHistorico` pela classe; depois
  `bool persistido = !IsPersisted; ExecutarCalculoSaldo(persistido)` — o saldo só é somado para itens **novos**
  (Q10) e nunca com `DesativaCalculoSaldo`.
- **Excluir:** subtrai o saldo e exclui (base).
- **`Assimilar` (331-378):** histórico, regime e natureza conforme o tipo de `DadosRateio` — movimento financeiro,
  documento, cancelamento de distribuição, devolução/estorno, movimento de cheque emitido e recebido, acerto de
  adiantamento (e a distribuição do rateio dele) e adiantamento usam a natureza devedora do item; liquidação/estorno
  usa também a lista de históricos; manutenção usa a natureza dela; reversão e contrapartida têm ramos próprios.

### 3.6 `SaldoRateioHelper` (OP-E5-36, 37 · CALC-E5-19..22)

- **Itens afetados (`GetObjetoIds`, 492-543):** só situação Normal. Por combinação das dimensões do item:

  | Dimensões | Linhas de `FINSALDORATEIO` afetadas | Saldo "geral" atualizado |
  | :--- | :--- | :--- |
  | classe | classe e cada ancestral (`IdClassePai`) | `FINCLASSE` de cada um |
  | centro de custo | centro de custo e ancestrais | `GLOCENTROCUSTO` de cada um |
  | classe + centro de custo | árvore do centro de custo + a linha classe×CC | só `GLOCENTROCUSTO` (Q12) |
  | classe + CC + projeto | árvore do projeto + classe×CC×projeto, classe×projeto, CC×projeto | `GLOPROJETO` |
  | classe + projeto | árvore do projeto + classe×projeto | `GLOPROJETO` |
  | CC + projeto | árvore do projeto + CC×projeto | `GLOPROJETO` |
  | **só projeto** | **nenhuma** | **nenhum** (Q11) |

  Os ancestrais ficam em cache por `"{filial}.{id}"`.
- **Valores (CALC-E5-19, 20):** linha "geral" = Credora ? +Valor : −Valor em `SaldoEconomico`/`SaldoFinanceiro`
  conforme o regime; linha normal = +Valor na coluna do regime × natureza (`TotalCredito/Debito` +
  `Economico/Financeiro`); saldo anterior das datas seguintes (só linhas normais) = Credora ? +Valor : −Valor.
  Subtrair inverte os sinais.
- **Linha nova (CALC-E5-21):** `SaldoAnteriorEconomico/Financeiro` = `SaldoEconomico/SaldoFinanceiro` da linha
  anterior (CALC-E3-04). Chave: filial + as três dimensões, com igualdade que trata `NULL`.
- **Recálculo (OP-E5-37 · CALC-E5-22):** `ReiniciarSaldo` (apaga `FINSALDORATEIO` da filial e zera o saldo das três
  tabelas) → `INSERT INTO FINSALDORATEIO (...) SELECT` das somas de `FINMOVIMENTORATEIO` (situação 288, regime
  185/186, natureza 30 ou não), por ramo conforme `UsaClasse`/`UsaCentroCusto`/`UsaProjeto`/precedência
  projeto×CC, com os pais sintéticos via `EXTENSO LIKE pai.EXTENSO + '.%'` (tipo 34 analítica / 33 sintética) e
  **`UNION`** entre os ramos (Q13) → `UpdateSaldoAnteriorRateio` (saldo anterior = soma de crédito − débito das
  datas anteriores; e o saldo das tabelas de classe/CC/projeto = última linha). `CommandTimeout = 4000`. Um dos
  ramos gera SQL inválido (DÚVIDA-E5-6).

### 3.7 `ContraPartidaRateioDoctoFinanceiro` (OP-E5-38 · CALC-E5-23)

Só usada por `LiquidacaoEstornoFormaPagto.cs:647` (forma cartão). Origem `LiquidacaoContraPartida`, regime
Econômico, natureza = documento a pagar ? Credora : Devedora; histórico *"Lançamento de contra partida feito pela
liquidação {0}, por utilizar a forma de pagamento cartão."*. `Processar`: percentual = valor da forma ÷ total da
liquidação; contrapartida do rateio da liquidação (percentual × 100, sem excluir o rateio existente) e das parcelas
(valor da parcela × percentual); cria um `Documento` assimilado da forma, atualiza o rateio e grava. **E6/E7**, com
a porta de rateio pendente (D2).

## 4. Dependências cross-módulo (portas)

| Porta | Usada por | Situação |
| :--- | :--- | :--- |
| Rateio do MOD-02 (`RateioMovto`, `RateioMovtoItem`, `ManutencaoRateio`) | OP-E5-32..35, 38; `OP-E1-05` | **pendente** (D2): recusa só quando há rateio a gravar |
| Classe sintética × analítica (`ValidacaoSinteticoAnalitico`) | `ItemFinanceiroOperacao.IdClasse` | porta de classe já usada no E3 |
| Árvores de classe / centro de custo / projeto (`IdxxxPai`, `EXTENSO`) | `SaldoRateioHelper` | leitura SQL (adapter só leitura) |
| Parâmetros `UsaClasse`, `UsaCentroCusto`, `UsaProjeto`, precedência projeto×CC | VAL-E5-55, recálculo | `IParametroRepository` (já existe) |
| `OP-E1-05` (`OperacaoDocumentoBase.AtualizarRateio`) | liquidação | continua no **E6**, sobre a porta de rateio |

## 5. Comportamentos preservados (Regra 5)

| # | Comportamento |
| :--- | :--- |
| Q10 | `MovtoFinanceiroRateio` só soma saldo para item **novo** (`persistido = !IsPersisted`); alterar um item gravado não mexe no saldo. |
| Q11 | Rateio só por projeto não atualiza nenhum saldo. |
| Q12 | Rateio classe + centro de custo não atualiza a árvore da classe, só a do centro de custo e a linha combinada. |
| Q13 | O recálculo une os ramos com `UNION`: linhas idênticas de ramos diferentes contam uma vez só. |
| Q14 | Valor de item digitado pelo usuário não é recalculado (`valorItemAlterado`), e o percentual é zerado. |
| Q15 | `IdAplicar = NaoAplicar` zera `Dias`. |
| Q16 | Item aplicado a documento a pagar sempre fica com `AplicarComissao = false`. |
| Q33 | A base do item usa o `IdAplicacao` do **cadastro** (percentual da parcela no parcelado Somar/Subtrair — CALC-E5-12), mas o acúmulo dos itens anteriores na base usa o `IdAplicacao` da **aplicação** (`SetBaseCalculoItemFinanceiro`). Os dois campos podem divergir. |
| Q34 | Quando o item deixa de se aplicar na data ou a base é 0, `CalcularItemFinanceiro` sai sem zerar: o item mantém o último valor calculado. |
| Q35 | `TotalAcrescimo`/`TotalDesconto` classificam pelo **sinal do cálculo** (desconto = cálculo de subtrair), e `TotalItensFinanceiros` pela **natureza** do cadastro: um item Somar devedor entra no acréscimo e subtrai do total dos itens (golden `credor_e_devedor_acrescimo`). |
| Q36 | `AplicarValorItem` mistura proporções: item com valor 0 usa a proporção da parcela no total bruto, os demais a do item no total; quando a parte arredondada passa do que falta (`pv > difParcela`), aplica o resto e para, sem mexer nas parcelas seguintes. |
| Q37 | O percentual da contrapartida do rateio (`lefo.Valor / le.ValorTotal`) e o valor por parcela não são arredondados (por exemplo, 33,3333333333333 % com dízima). |

## 6. Dúvidas

| # | Dúvida | Proposta |
| :--- | :--- | :--- |
| DÚVIDA-E5-6 | No recálculo, com classe + centro de custo + projeto e precedência do projeto, `sqlProjeto` é montado a partir de `sqlCentroCusto` ainda nulo, e o `SELECT` sai com colunas a menos — o SQL do `UNION` é inválido e o recálculo falha nessa configuração. | **Decidido (2026-12-26):** decidir quando o recálculo do rateio for implementado, junto com a migração do rateio do MOD-02. |
| DÚVIDA-E5-7 | `AplicacaoItemFinReversao` não tem consumidor fora da fábrica, e o texto lang1 nunca é usado. | Não migrar no E5; confirmar no E8 (reversão). |
| DÚVIDA-E5-8 | O saldo do rateio grava colunas de `GLOCENTROCUSTO` e `GLOPROJETO` (MOD-02) e de `FINCLASSE`. `FINMOVIMENTORATEIO` só é gravada pelo rateio, que está pendente (D2). | **Decidido (2026-12-26):** adiar. A análise e as fichas (CALC-E5-19..22) ficam prontas; o motor (OP-E5-36, 37) entra com a migração do rateio do MOD-02. |
| DÚVIDA-E5-9 | O texto de `ValorInvalidoMensagem.ValorForaFaixa` está num recurso que não veio no snapshot (o mesmo caso da `VAL-E4-17`). | Usar o texto já adotado no E4 (`DocumentoValidador.MsgValorForaFaixa`, *"Valor fora da faixa permitida."* com o prefixo de valor inválido). |

## 7. Pendências

- **E5-T01c:** telas (`FTransferenciaContas`, `FConciliacaoBancaria`, `FMovimentoCaixaBanco`,
  `FRecalculoSaldoFinanceiro`, `FMovimentoRateioFinanceiro`) e o gate `/analyze MOD-05 --epico E5`.
- **E5-T04:** `[Fact]` de `VAL-E1-11` no validador do item financeiro.
- **E6:** aplicação do item na liquidação (OP-E5-28..31, CALC-E5-12..18), `OP-E1-05`; **E6/E7:** contrapartida do cartão.
- **E5-T09:** avisos do cadastro do item (VAL-E5-62).
