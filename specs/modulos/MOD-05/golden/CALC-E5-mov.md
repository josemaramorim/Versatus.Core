# Fichas de paridade — `CALC-E5-01..11` (movimento, saldo do caixa/banco e formas) · E5-T01a

> Planejamento dos golden tests do movimento financeiro. Fórmulas em `matriz-rot.md#E5-movimento`.
> **Os valores não estão aqui**: `FINMOVIMENTO` e `FINSALDOCAIXABANCO` estão vazias no banco de dev e não há
> base de homologação (DÚVIDA-R3). Os golden são gerados na **E5-T05** executando o código legado compilado
> em .NET Framework 4, como no E2-T08/E3-T09/E4-T06 (`golden/legado/GeradorGoldenE5.cs` →
> `tests/Versatus.GestaoFinanceira.Tests/E5/golden/CALC-E5-*.csv`, `origem=legado`), com igualdade exata de
> `decimal` (Artigo IX.3). O arredondamento é o `ArredondamentoFinanceiro` do E3-T09 (`Funcoes.Arredondar`,
> `double`, 15 dígitos); como no E4-T06, as fórmulas que o legado calcula em `double` são calculadas em
> `double` no novo.

| CALC | Entradas | Casos a gerar (mínimo) | Armadilha a provar |
| :--- | :--- | :--- | :--- |
| **CALC-E5-01** ValorCalculoSaldo | `Valor`, `valorCarregado` | novo (carregado 0); aumento; redução (negativo); igual (0); dízima de 0,005 | arredondamento a 2 casas da diferença |
| **CALC-E5-02** ValorMovtoConciliacao | `Valor`, natureza | credora; devedora | sinal |
| **CALC-E5-03** Marcas de saldo | persistido, situação, conciliado × carregado, `ValorCalculoSaldo` | novo; novo conciliado; alteração com aumento (conciliado e não); **alteração com redução** (Q2 — nenhuma marca); conciliar sem alterar valor (Q3 — `valorCarregado = 0`); cancelado; exclusão | as duas regras de borda Q2 e Q3 |
| **CALC-E5-04** Valores por item | natureza, situação, conciliado, operação (`Cheque`, `LancaConciliado`), `index` | caixa credora/devedora; conta banco não conciliado e conciliado; com cheque; saldo diário normal e cancelado; conciliação conciliar/desconciliar; adicionar × subtrair | combinação de três sinais (situação × natureza × conciliado) |
| **CALC-E5-05** Saldos anteriores seguintes | idem | movimento numa data com 2 datas seguintes; conciliado × não | sinal da natureza só no saldo anterior |
| **CALC-E5-06** Linha nova | saldo e conciliado da última linha anterior | sem linha anterior; com linha anterior; anterior com saldo negativo | usa `Saldo` calculado (CALC-E3-01), não `SaldoAnterior` |
| **CALC-E5-07** Acumulação | vários itens na mesma chave/data | 2 movimentos no mesmo dia; inclusão + exclusão na mesma transação (soma 0); valores com 8 casas | `Arredondar(…, 8)`; DÚVIDA-E5-4 (notação científica) |
| **CALC-E5-08** Recálculo | movimentos normais/cancelados/conciliados em várias datas, saldos persistidos | caixa; banco com conciliados em outra data; cheque emitido pendente; recálculo a partir de uma data intermediária | encadeamento do saldo anterior; data de conciliação ≠ data do movimento |
| **CALC-E5-09** Troco | total das formas, total da liquidação, troco já informado | sem troco; troco exato; troco parcial já informado; formas menores que o total | `v <= 0 → 0` antes de subtrair |
| **CALC-E5-10** Disponível do abatimento | valor, liquidado, cancelado do documento | sem liquidação; parcial; quitado (0) | arredondamento a 2 casas |
| **CALC-E5-11** Limite ao disponível | valor pedido, disponível, limitar | disponível 0; pedido maior; pedido menor; sem limite (troco do crédito) | `<= 0 → 0` |

`CALC-E5-04..08` dependem do motor de saldo do framework legado (`SaldoManager` com transação e
`PersistenceBroker`). No gerador, chamar as funções puras (`CalcularValores`, `CalcularSaldos`,
`ValidarControleSaldo`) com objetos mínimos sem banco, como nos `GeradorGoldenE2/E3/E4.cs`; o `UPDATE`/`INSERT`
(OP-E5-11) e o recálculo completo (`CALC-E5-08`) são conferidos por teste `BancoReal` com rollback na E5-T06.
Se algum não puder ser instanciado fora do Remoting, registrar como `DÚVIDA` na E5-T05, em vez de calcular o
esperado à mão.

**Gerado na E5-T05a (2026-12-26).** `golden/legado/GeradorGoldenE5.cs` (csc do .NET Framework 4, cultura pt-BR) grava
13 CSV em `tests/Versatus.GestaoFinanceira.Tests/E5/golden/` (`CALC-E5-01` a `08`, `09` a `11` e `24`), lidos pelos testes
`E5/Parity/SaldoCaixaBancoParityTests` e `E5/Parity/FormaPagamentoParityTests`. Nada ficou como `DÚVIDA`: o recálculo
(`CALC-E5-08`) roda com o `IDataReader` de um `DataTable` com as colunas do SQL do legado, e o `UPDATE`/`INSERT` é
trocado pelo registro dos valores. A golden mostrou que o legado conta em `double` (100 − 99,995 = 0,00); por isso o
motor novo e os cálculos das formas (`CALC-E5-09`, `10`) contam em `double`, como o E4.
