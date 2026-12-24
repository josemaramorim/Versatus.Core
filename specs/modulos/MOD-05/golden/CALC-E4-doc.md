# Fichas de paridade — `CALC-E4-01..12` (documento) · E4-T01

> **Status (E4-T06, 2026-12-23):** golden **gerados** para CALC-E4-01..11 executando o legado (`golden/legado/GeradorGoldenE4.cs` → `tests/Versatus.GestaoFinanceira.Tests/E4/golden/CALC-E4-*.csv`, `origem=legado`), todos com igualdade exata no código novo. Sem golden: `CALC-E4-12` (contratos, fora do MOD-05).

> Planejamento dos golden tests do lado do documento. Fórmulas em `matriz-rot.md#E4-documento`.
> **Os valores não estão aqui**: as tabelas `FINDOCUMENTO*` estão vazias no banco de dev e não há
> base de homologação (DÚVIDA-R3). Os golden são gerados no **E4-T06** executando o código legado
> compilado em .NET Framework 4, como no E2-T08/E3-T09 (`golden/legado/GeradorGoldenE4.cs` →
> `tests/Versatus.GestaoFinanceira.Tests/E4/golden/CALC-E4-*.csv`, `origem=legado`), com igualdade
> exata de `decimal` (Artigo IX.3). O arredondamento é o `ArredondamentoFinanceiro` do E3-T09, que
> reproduz o `Funcoes.Arredondar` do legado (`double`, 15 dígitos).

| CALC | Entradas | Casos a gerar (mínimo) | Armadilha a provar |
| :--- | :--- | :--- | :--- |
| **CALC-E4-01** ValorParcelado | `Valor`, lista de `Tributo.Valor` | sem tributo; 1 tributo; 3 tributos com dízima; tributo maior que o valor (negativo) | arredondamento a 2 casas da diferença |
| **CALC-E4-02** ValorPendente | parcelado, liquidado, cancelado, revertido | zerado; parcial; quitado exato; resíduo de 0,005 | arredondamento só no fim |
| **CALC-E4-03** Situação | situação atual, os 4 valores | Cancelado mantido; liquidado = revertido = 0 com cancelado > 0 → Aberto (Q6); igual a 8 casas; igual só a 2 casas; menor → Parcial | dupla comparação 8/2 casas sobre `double` |
| **CALC-E4-04** Tributo | base, % ou valor | % → valor; valor → %; base 0; % com 8 casas (`numeric(12,8)`) | `% / 100` antes de multiplicar; % derivado com 2 casas |
| **CALC-E4-05** % rateio da parcela | nº de parcelas, valor da parcela, `Valor` | 1 parcela (100 fixo); 3 parcelas com dízima; com tributo retido (soma < 100 — Q5) | sem arredondamento, divisor = `Valor` bruto |
| **CALC-E4-06** Valor digitado do rateio | itens (%/valor, natureza), `PagarReceber` | Pagar × Receber; natureza devedora/credora; % e valor | sinal |
| **CALC-E4-07** Valor do rateio | modo (cancelamento/classe/demais) | os 3 ramos | escolha da base |
| **CALC-E4-08** Parcelas do cartão | valor, N, `DiaLancamento`, data, feriados, % taxa | N = 1, 3 (dízima), 12; vencimento caindo em fim de semana/feriado | última absorve a diferença; dia acumulado (Q11) |
| **CALC-E4-09** Cancelamento | parcelas marcadas (pendente, liquidado), valores do documento | cancelar todas; só parte; parcela com liquidação parcial; documento LiquidadoParcial | `Arredondar` a cada soma + transição de situação |
| **CALC-E4-10** Base do item financeiro | base informada, aplicação, aplicar, parcela | base 0 (pendente); `ValorParcelado` + Somar; + Subtrair; outra aplicação | divisão por `ValorParceladoOriginal` |
| **CALC-E4-11** Total de itens da parcela | itens, vencimento, data base | só acréscimo; só desconto; ambos; data base antes/depois do vencimento (`|dias|`) | arredondamento a cada item (usa `CALC-E1-01..06`) |
| **CALC-E4-12** Rateio por contrato | `oc.ValorTotal`, total do objeto, total financeiro | — | **fora do MOD-05**: sem golden no E4 |

Os casos de `CALC-E4-04`, `06`, `07`, `10` e `11` dependem de objetos do framework legado (`ITributo`,
`RateioMovto`, `IItemFinanceiro`); no gerador, montar as entradas como nos `GeradorGoldenE2/E3.cs` (objetos
mínimos sem banco). Se algum não puder ser instanciado fora do Remoting, registrar como `DÚVIDA` no E4-T06,
em vez de calcular o esperado à mão.
