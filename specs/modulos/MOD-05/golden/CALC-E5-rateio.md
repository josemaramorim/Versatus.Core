# Fichas de paridade — `CALC-E5-12..23` (aplicação do item financeiro e saldo do rateio) · E5-T01b

> Planejamento dos golden tests. Fórmulas em `matriz-rot.md#E5-item-rateio`.
> **Os valores não estão aqui**: `FINMOVIMENTORATEIO` e `FINSALDORATEIO` estão vazias no banco de dev e não há base
> de homologação (DÚVIDA-R3). Os golden são gerados executando o código legado compilado em .NET Framework 4, como
> no E4-T06 (`golden/legado/GeradorGoldenE5.cs` → `tests/Versatus.GestaoFinanceira.Tests/E5/golden/CALC-E5-*.csv`,
> `origem=legado`), com igualdade exata de `decimal` (Artigo IX.3). Arredondamento = `ArredondamentoFinanceiro`
> (`double`, 15 dígitos); fórmulas em `double` no legado ficam em `double` no novo (E4-T06).
> `CALC-E5-12..18` e `23` são usadas pela liquidação: os golden são gerados na E5-T05 e consumidos pelo **E6**.
> `CALC-E5-19..22` dependem da decisão do gate sobre o motor do rateio (DÚVIDA-E5-8).

| CALC | Entradas | Casos a gerar (mínimo) | Armadilha a provar |
| :--- | :--- | :--- | :--- |
| **CALC-E5-12** Base do item | valor liquidado, valor parcelado original, aplicação, cálculo | `ValorParcelado` + Somar; + Subtrair; `ValorCalculado`; parcelado com dízima (1/3) | percentual arredondado a 2 casas |
| **CALC-E5-13** Cálculo do item | base, vencimento, liquidação, item (cálculo, dias, valor) | antes e depois do vencimento; `NaoAplicar`; base 0; valor digitado (não recalcula) | `abs(vencimento − liquidação)` em dias |
| **CALC-E5-14** Sinal | valor digitado, tipo de cálculo | acréscimo; desconto positivo (vira negativo); desconto negativo | `Valor` zerado |
| **CALC-E5-15** Totais | itens de acréscimo e desconto | só acréscimo; só desconto; misto; sem data base | data do sistema como padrão |
| **CALC-E5-16** Total dos itens | itens credores e devedores | credor; devedor; misto com 0,005 | arredondamento a 2 casas |
| **CALC-E5-17** Distribuição | itens por parcela, novo valor, total bruto | aumento; redução; novo 0; item com valor 0 (usa a proporção da parcela); resto de centavo no último | `pv > difParcela` interrompe |
| **CALC-E5-18** Comissão | itens com e sem `AplicarComissao` | só com comissão; misto; desconto | sinal do desconto |
| **CALC-E5-19** Valores do saldo | natureza, regime, geral × normal, subtrair | as 4 combinações natureza × regime; geral credora/devedora; exclusão | coluna certa por combinação |
| **CALC-E5-20** Anteriores | item numa data com 2 datas seguintes | credora; devedora; exclusão | só nas linhas normais |
| **CALC-E5-21** Linha nova | saldo da última linha anterior | sem anterior; com anterior; anterior negativa | usa o saldo, não o anterior |
| **CALC-E5-22** Recálculo | movimentos de rateio em várias datas e dimensões, parâmetros | só classe; classe + CC; classe + CC + projeto sem precedência; linhas duplicadas entre ramos | `UNION` colapsa duplicadas (Q13); ramo inválido (DÚVIDA-E5-6) |
| **CALC-E5-23** Contrapartida | valor da forma, total da liquidação, valor das parcelas | forma = total; forma parcial; 3 parcelas com dízima | percentual sem arredondar |

**Gerado na E5-T05b (2026-12-26).** `golden/legado/GeradorGoldenE5Item.cs` (csc do .NET Framework 4, cultura pt-BR) copia
literalmente `AplicacaoItemFin`, `AplicacaoItemFinLista`, `AplicacaoItemFinGeral`, `AplicacaoItemFinGeralLista.TotalItensFinanceirosComissao`,
`ContraPartidaRateioDoctoFinanceiro` e a composição de `ItemFinanceiroBase`, e grava 7 CSV em
`tests/Versatus.GestaoFinanceira.Tests/E5/golden/` (`CALC-E5-12` a `18` e `23`; `15` e `16` no mesmo arquivo), lidos por
`E5/Parity/AplicacaoItemFinanceiroParityTests`. Os itens dos casos não têm índice econômico (a conversão é a `CALC-E3-05`, já
provada no E3), e o `RateioMovto` do MOD-02 não roda: o gerador registra só os números que a contrapartida entrega a ele.
Nada ficou como `DÚVIDA`. As armadilhas da tabela acima estão nos casos: percentual parcelado com dízima (`parcelado_dizima`),
valor digitado (`valor_digitado_nao_recalcula`), `Valor` zerado ao digitar, data do sistema (`sem_data_base_usa_sistema`),
0,005 (`natureza_mista_meio_centavo`), interrupção `pv > difParcela` (`interrompe_pv_maior`) e percentual sem arredondar
(`tres_parcelas_dizima`). `CALC-E5-19..22` continuam adiadas para a migração do rateio do MOD-02 (DÚVIDA-E5-8).
