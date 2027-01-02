# Spec — Cadastro de Tipo de comissão (FTipoComissao)

> **Versão:** 1.0 — aprovada pelo usuário em 2027-01-02 (TC-D1..TC-D8 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · papéis comuns, tarefa 3 (antes do papel Comissionado, Regra 18)
> **Branch:** `feat/mod-02-tipo-comissao`
> **Legado:** `cliente/cliente.aplicativo/aplicativo.acesso.global/FTipoComissao.cs` (394 l),
> `FTipoRegraComissao.cs` + `.Designer.cs`, `servidor/objeto de negócio/acesso.global/TipoComissao.cs` (397 l),
> `TipoComissaoRegra.cs` (578 l), `TipoComissaoRegraLista.cs`; enum `RegraComissao` (`geral/TipoEnumeradoObjeto.cs:1037`),
> `TipoCalculoComissao` (`geral/tipoenumerado.cs:3894`, grupo 895).

## 1. Objetivo

O papel Comissionado (`GLOCOMISSIONADO.IDGLOTIPOCOMISSAO`) precisa do cadastro de Tipo de comissão antes dele (Regra 18).
Esta tarefa migra a tela "Tipo comissão" (rotina 97 do menu): descrição, ativo, os percentuais de venda e de liquidação,
a auditoria e a aba "Tipo regra", com as regras de busca da comissão.

## 2. Banco (banco de dev)

- `GLOTIPOCOMISSAO`: `IDGLOTIPOCOMISSAO` int (sequencial `TipoComissao`), `DESCRICAO` varchar(100) NOT NULL,
  `PERCENTUALVENDA` / `PERCENTUALRECEBIMENTO` / `PERCENTUALPEDIDO` numeric(8,4) nulos (default 0), `ATIVO` smallint,
  auditoria (`IDGLOUSUARIOINCLUSAO`, `DATAINCLUSAO`, `HORAINCLUSAO` e os de alteração).
  - 3 registros: "Comissao sobre a Venda" (100/0/0), "Comissao sobre a Liquidacao" (0/100/0),
    "Comissao Venda e Liquidacao" (50/50/0), todos ativos.
- `GLOTIPOCOMISSAOREGRA`: `IDGLOTIPOCOMISSAOREGRA` int (sequencial `TipoComissaoRegra`), `IDGLOTIPOCOMISSAO` NOT NULL,
  `PRIORIDADE` int, `VALORBINARIO` int, e as marcas smallint: `UTILIZAPERCENTUALPADRAO`, `ASSUMIRPERCENTUAL`,
  `SAIRREGRACOMISSAO`, `USACOMISSIONADO`, `USAESTOQUE`, `USATABELAPRECO`, `USAGRUPO`, `USAESTADO`, `USAQTDE`, `USAVALOR`,
  `USACONDICAOPAGAMENTO`, `USAAREAVENDA`, `USATIPOCOMISSAO`, `USADESCONTO`, `USAACRESCIMO`, `USALINHA`, `USAFABRICANTE`
  e `USAEQUIPE` (no banco, mas **não** na classe do legado: fica sempre 0, pelo default). Vazia no dev.
- Quem usa o tipo (FK): `GLOCOMISSIONADO.IDGLOTIPOCOMISSAO`, `VENREGRACOMISSAO.IDGLOTIPOCOMISSAO` e
  `.IDGLOTIPOCOMISSAOAPLICAR`. As duas estão vazias no dev.
- Parâmetro `CalculoComissao` (`GLOPARAMETRO` 232, por filial, enumerado do grupo 895: 896 Simples, 897 Intermediário,
  898 Avançado). Sem valor gravado no dev.
- Não precisa de SQL novo.

## 3. Regras do legado

**Tipo de comissão (`TipoComissao`)**
- TC-01: novo nasce com Ativo marcado e "% na venda" = 100 (construtor).
- TC-02: cada percentual aceita de 0 a 100; fora disso, `ValorForaFaixa` ("Valor inválido.\r\nValor fora da faixa
  permitida.", o mesmo texto já usado no Cliente).
- TC-03: ao gravar, a soma venda + liquidação + pedido precisa dar 100: "A soma dos percentuais deve ser igual a 100%."
- TC-04: auditoria — na inclusão grava usuário, data e hora de inclusão; na alteração, os de alteração.
- TC-05: a descrição é obrigatória (coluna NOT NULL; o `FBaseCadastro` exige o campo Nome).
- TC-06: o campo "% no pedido" existe, mas está escondido na tela (`Visible = false`); ele entra na soma.

**Tela (`FTipoComissao`)**
- TC-07: com `CalculoComissao` **Avançado** (898), a aba "Tipo regra" aparece; nos outros valores fica escondida.
- TC-08: ao gravar, se `CalculoComissao` está vazio ou é **Simples** (896), a tela informa — sem impedir a gravação:
  "O tipo de comissão somente pode ser executado se estiver configurado no parâmetro por filial, o tipo de cálculo de
  comissão para 'Avançado ou Intermediário'. Verifique."

**Regra do tipo de comissão (`TipoComissaoRegra`, diálogo `FTipoRegraComissao`)**
- TR-01: campos: Prioridade ("Ordem de execução da regra do tipo de comissão"); três marcas de aplicação ("Assumir %
  comissão informado na regra…", "Assumir % comissão cadastrado no comissionado…", "Após aplicado esta regra encerrar a
  busca de outras regras"); e 14 marcas de filtro (Tipo comissão, Comissionado, Grupo estoque, Item estoque, Linha,
  Fabricante, Valor, Quantidade, Desconto, Acréscimo, UF cliente, Área venda, Condição pagamento, Tabela preço).
- TR-02: ao confirmar o diálogo, pelo menos um filtro precisa estar marcado: "Deve ser marcado opção do filtro da regra
  de comissão."
- TR-03: ao gravar, `VALORBINARIO` = soma dos valores de `RegraComissao` das marcas de filtro ligadas (Comissionado 2,
  Estoque 4, Tabela preço 8, Grupo 16, Estado 32, Quantidade 64, Valor 128, Condição pagamento 256, Área venda 512,
  Tipo comissão 1024, Desconto 2048, Acréscimo 4096, Linha 8192, Fabricante 16384).
- TR-04: a lista sai ordenada pela prioridade; as regras são gravadas e excluídas junto com o tipo (`ListPersist`).

## 4. Decisões para aprovação

- **TC-D1: tela própria, como o Histórico padrão e o Índice econômico (Regra 22 conferida).** O cadastro em grade não
  serve: faltam campo decimal, a grade filha das regras e o quadro de auditoria — seriam três extensões de um cadastro
  só, acima do limite da Regra 22. Lista (descrição, ativo, % venda, % liquidação) e formulário com as abas Geral e
  Tipo regra. Menu: rotina 97.
- **TC-D2: "% no pedido" fica escondido, como no legado (TC-06),** mas é gravado e entra na soma. Os três registros do dev
  têm 0 nele.
- **TC-D3: o servidor confere TC-02, TC-03 e TC-05**, com os textos do legado. A descrição vazia usa a mensagem dos
  cadastros de Histórico padrão e Índice econômico ("O campo Descrição é obrigatório"). O servidor corta a descrição em
  100.
- **TC-D4: parâmetro `CalculoComissao` pela Regra 21.** A leitura do `FTipoComissao.cs` entra no manifesto; testes para
  os valores vazio, 896, 897 e 898 (aba visível só com 898; aviso só com vazio ou 896). O aviso volta na resposta da
  gravação, como os avisos da Entidade, e não impede gravar. A leitura do `FEntidade.cs` (PAR-05) continua lacuna até o
  papel Comissionado; o teto de lacunas não sobe.
- **TC-D5: regras editadas num diálogo, como no legado,** com as mesmas três marcas de aplicação e os 14 filtros. O
  diálogo recusa confirmar sem filtro (TR-02) e o servidor confere de novo. `USAEQUIPE` é gravado sempre 0.
- **TC-D6: as regras vão junto com a gravação do tipo** (lista que vem substitui a gravada: incluir, alterar, excluir;
  lista ausente não mexe). Excluir o tipo exclui as regras.
- **TC-D7: mensagem nova ao excluir um tipo usado por comissionado ou por regra de comissão de venda:** "O tipo de comissão
  está vinculado a comissionados ou regras de comissão e não pode ser excluído." No legado, isso dá erro de FK do banco.
- **TC-D8: Lookup `tipoComissao` no catálogo, com botão Info** (abre este cadastro), para o papel Comissionado usar em
  seguida. Busca só dos ativos; o código exato acha também o inativo, como nos outros cadastros.

## 5. Tela

- Lista paginada (descrição, ativo, % na venda, % na liquidação), busca pela descrição.
- Aba Geral: Descrição, Ativo, quadro "Disponibilizar a comissão proporcionalmente" com "% na venda" e "% na liquidação"
  (duas casas na tela; o banco guarda quatro), e o quadro de auditoria só depois de gravado.
- Aba Tipo regra (só com `CalculoComissao` = Avançado): grade "Definir a parametrização da regra de comissão" com
  Prioridade e as marcas (colunas na ordem do `ColunaGrade` do legado), e o diálogo "Parametrização da regra da
  comissão" para incluir e alterar.

## 6. Servidor

- Entidades `TipoComissao` e `TipoComissaoRegra` (POCOs), mappings Fluent API, DbSets.
- `TipoComissaoService`: paginação (materializada, SQL 2008), obter, criar, alterar, excluir, lookup; regras TC-02/03/05,
  TR-02/03, TC-D6/TC-D7; aviso TC-08.
- `TipoComissaoController` (`api/TipoComissao`), no padrão do Índice econômico.

## 6a. Notas da implementação

- A tela pergunta o `CalculoComissao` por `GET api/TipoComissao/contexto` (valor da filial logada e se a aba Tipo regra
  aparece), em vez de ler o parâmetro no front: o servidor resolve o nível Filial como o legado.
- Percentuais e as marcas `USADESCONTO`/`USAACRESCIMO` aceitam nulo no banco: a entidade usa tipos anuláveis e o serviço
  lê nulo como 0/false (achado do teste de mapeamento contra o banco de dev).
- A soma dos percentuais é conferida em 4 casas (as do banco), sem erro de ponto flutuante na tela.
- Regra 21: `FTipoComissao.cs`, `TipoComissao.cs` e `TipoComissaoRegra.cs` entraram no manifesto; a linha PAR-05 cita a
  nova leitura (`FTipoComissao.cs:389`) e os testes dela, e continua lacuna pela leitura do `FEntidade.cs` (papel
  Comissionado, RV-37). Teto de lacunas inalterado (44).
- A barra de abas segue a regra do front responsivo (rola para o lado, com setas no toque).

## 7. Testes

- Unidade (SQLite): padrões do novo; cada percentual fora da faixa; soma ≠ 100 (inclusive com o pedido); descrição
  vazia; auditoria na inclusão e na alteração; regras (sem filtro recusa, valor binário de cada marca e da soma, ordem
  por prioridade, incluir/alterar/excluir pela lista, lista ausente); excluir com regras; trava TC-D7; aviso TC-08 para
  cada valor do parâmetro (Regra 21).
- Banco de dev (com rollback): colunas das duas tabelas contra o mapeamento; a leitura dos 3 tipos do dev; incluir e
  excluir um tipo com uma regra.
- Front (Vitest): schema (faixa, soma, descrição), o valor da aba Tipo regra por parâmetro, o diálogo sem filtro, a rota
  da rotina 97 e o Lookup com Info.
