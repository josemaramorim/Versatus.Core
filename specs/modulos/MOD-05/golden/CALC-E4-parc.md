# Fichas de paridade — `CALC-E4-13..25` (parcela e movimento) · E4-T02

> **Status (E4-T06, 2026-12-23):** golden **gerados** para CALC-E4-13..25 executando o legado (`golden/legado/GeradorGoldenE4.cs` → `tests/Versatus.GestaoFinanceira.Tests/E4/golden/CALC-E4-*.csv`, `origem=legado`), todos com igualdade exata no código novo. Sem golden: `CALC-E4-12` (contratos, fora do MOD-05) e `CALC-E4-20` (vencimento padrão — depende da `CondicaoPagamento` do MOD-02, pendente).

> Planejamento dos golden tests do lado da parcela. Fórmulas em `matriz-rot.md#E4-parcela`.
> Como em `golden/CALC-E4-doc.md`: **os valores não estão aqui**. As 4 tabelas estão vazias no banco de dev
> (DÚVIDA-R3) → gerados no **E4-T06** executando o legado em .NET Framework 4
> (`golden/legado/GeradorGoldenE4.cs` → `tests/Versatus.GestaoFinanceira.Tests/E4/golden/CALC-E4-*.csv`,
> `origem=legado`), com igualdade exata de `decimal` e o `ArredondamentoFinanceiro` do E3-T09.

| CALC | Entradas | Casos a gerar (mínimo) | Armadilha a provar |
| :--- | :--- | :--- | :--- |
| **CALC-E4-13** Pendente da parcela | valor, liquidado, cancelado, revertido | zerado; parcial; quitada; resíduo de 0,005 | arredondamento só no fim |
| **CALC-E4-14** Valor original | valor da parcela, valor e parcelado do documento | sem tributo (igual); com tributo; parcelado 0 | proporção sobre o bruto |
| **CALC-E4-15** Valor convertido | valor, parcelado e convertido do documento | índice padrão; índice com cotação de 4 casas; parcelado 0 (→ 0, Q19) | `finally` atribui 0 |
| **CALC-E4-16** Situação | situação, liquidado, cancelado, revertido, valor | Cancelado mantido; só cancelado → Aberto; igual a 8 casas; igual só a 2 casas; menor → Parcial | dupla comparação em `double` |
| **CALC-E4-17** Arredondamento das parcelas | parcelas, parcelado, `IdParcelaArredondamento` | 100/3 na última; 100/3 na primeira; diferença negativa; 7 parcelas com dízima | diferença a 8 casas |
| **CALC-E4-18** Valor da parcela nova | parcelado, total já digitado | resto positivo; resto zero; resto negativo | 2 casas |
| **CALC-E4-19** Recálculo | parcelas, parcelado, condição (`AlteraParcelas`, tipo, % divisão) | proporcional; divisão igual; não parcelada (valor inteiro em todas — Q11); parcelada com % | arredondamento por parcela + CALC-E4-17 |
| **CALC-E4-20** Vencimento padrão | condição, emissão, vencimentos anteriores | informado; condição nula; dias entre parcelas (1ª, 2ª, além das regras); mês comercial; dia fixo; dias úteis; faixa; semanal | **golden gerados na E4-T07a0** (`golden/legado/GeradorGoldenE4Condicao.cs` → `CALC-E4-20-vencimento-padrao.csv`, 10 casos) |
| **CALC-E4-26** Parcelas geradas pela condição | condição (tipo, vencimento, parcelamento, divisão, dias, quantidade, mês comercial, arredondamento, dia da semana, regras), valor base, data base | parcelada por % e por quantidade; arredondamento na 1ª e na última; à vista; prorroga/antecipa fim de semana e feriado; mês comercial; dia fixo (com limite e dia 31 em fevereiro → erro); dias úteis; sem regras; faixa; semanal; tipo nulo | **golden gerados na E4-T07a0** (`CALC-E4-26-gerar-parcela.csv`, 31 casos); valores sem arredondamento (15 dígitos) |
| **CALC-E4-21** Atualização do título | movimento (tipo, valor, itens), parcela, documento | liquidação parcial; liquidação total; estorno; itens com desconto e acréscimo | sinal do estorno; nomes trocados (Q5) |
| **CALC-E4-22** Totais de itens do movimento | itens (natureza, desconto, comissão, valor calculado) | só acréscimo; só desconto; item credor marcado como desconto (critérios diferem — Q13); comissão negativa | três totais com regras diferentes |
| **CALC-E4-23** Conversão e variação cambial | valor, total, índices, cotação, parcela (valor e convertido) | mesmo índice; índice diferente com variação positiva e negativa | sem arredondamento na variação |
| **CALC-E4-24** Contra-partida de rateio | parcelado, contra-partida, total da liquidação | sem contra-partida; contra-partida parcial | sem arredondamento |
| **CALC-E4-25** Dias de atraso | data do movimento, vencimento | antecipado; no dia; atrasado; virada de ano | `TimeSpan.Days` (trunca) |
