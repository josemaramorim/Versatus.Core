# Spec Funcional: Índice econômico (FIndiceEconomico)

> **Tipo:** Spec Funcional — tarefa `E5-T09b0c0` (Regra 18, pré-requisito da tela do Item financeiro)
> **Módulo dono:** Acesso Global — MOD-02 (`Versatus.AcessoGlobal`); resolve a pendência **PX-06** do MOD-05
> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-28 (IE-D1 e IE-D2 como propostos)
> **Padrão de Tela:** **Padrão A — CRUD** (`FIndiceEconomico : FBaseCadastro`, rotina 36 "Indice econômico")
> **Legado (tela):** `cliente/cliente.aplicativo/aplicativo.acesso.global/FIndiceEconomico.cs` (346 l)
> **Legado (objeto):** `servidor/objeto de negócio/acesso.global/IndiceEconomico.cs` (436 l), `IndiceEconomicoValor.cs` (207 l)

---

## 1. Resumo e Objetivo

Cadastro dos índices econômicos (moedas e indicadores) usados na conversão de valores do documento, da parcela e do
item financeiro. Cada índice tem descrição, sigla, tipo (moeda ou indicador), tipo de correção (diária ou mensal), o
que fazer em dias não úteis e o número de casas decimais. Os **valores** de cada dia ou mês são lançados numa tela
própria do legado (`FIndiceEconomicoValor`, rotina 37), que fica fora desta tarefa (§8).

## 2. Mapeamento de Entidades e Banco de Dados

Tabela `GLOINDICEECONOMICO` (1 linha no banco de dev: "Real", R$; sem trigger), PK `IDGLOINDICEECONOMICO` pelo
sequencial **`IndiceEconomico`** (`GLOSEQUENCIAL` 14, tipo Sistema; `AutoSequencial` do legado). Sem colunas de auditoria.

| Coluna | Tipo | Nulo | Propriedade | Observação |
| :--- | :--- | :--- | :--- | :--- |
| `IDGLOINDICEECONOMICO` | int | não | `IdIndiceEconomico` | sequencial |
| `DESCRICAO` | varchar(50) | não | `Descricao` | |
| `SIGLA` | varchar(10) | não | `Sigla` | |
| `ATIVO` | smallint | não | `Ativo` | bool ↔ smallint; novo = ativo |
| `IDTIPOINDICE` | int | sim | `IdTipoIndice` | enumerado 102 (§6.2); novo = Moeda (104) |
| `IDTIPOCORRECAO` | int | sim | `IdTipoCorrecao` | enumerado 108; novo = Diária (109) |
| `IDMODOCORRECAO` | int | sim | `IdModoCorrecao` | enumerado 105, "Em dias não úteis"; novo = Usar valor anterior (106) |
| `CASASDECIMAIS` | int | não | `CasasDecimais` | 0 a 5 (spin do legado) |
| `MOEDASINGULAR` / `MOEDAPLURAL` | varchar(10) | sim | `MoedaSingular` / `MoedaPlural` | o objeto do legado mapeia, mas a tela não mostra: mapeadas e **preservadas** na alteração (o "Real" tem "real"/"reais") |
| `DIASUTEIS` | smallint | não | **não mapeada** | o objeto do legado não usa; a inclusão fica com o default do banco (FALSO) |

**Valores** (`GLOINDICEECONOMICOVALOR`, PK índice + `DATAINDICE`, 0 linhas no banco de dev): filhos do índice
(`IndiceEconomicoValorLista`); a tela de cadastro não os edita, mas a exclusão os remove (§6, OP-IE-03).

**FKs que apontam para a tabela** (14 colunas): `FINDOCUMENTO` (2), `FINDOCUMENTOMOVTO`, `FINDOCUMENTOPARCELA`,
`FINITEMFINANCEIRO`, `GLOINDICEECONOMICOVALOR`, `COMRECEBIMENTO`, `COMRECEBIMENTOPARCELA`, `CTRCONTRATOFINANCEIRO`,
`CTRCONTRATOFINANCEIROPARCELA`, `CTRTIPOCONTRATO`, `VENDOCUMENTOPARCELA`, `VENTABELAPRECO`, `VENTABELAPRECOESTOQUE`.
No banco de dev o índice 1 é usado por uma tabela de preço.

**Regra 18:** as FKs da tabela são só para `GLOTIPOENUMERADO`. Nenhuma FK nova sem cadastro.

## 3. Requisitos Arquiteturais & Boas Práticas

- Backend no `Versatus.AcessoGlobal`, no padrão do Tipo de documento: POCO `IndiceEconomico`, `IndiceEconomicoMapping`
  (Fluent API), `IIndiceEconomicoService`/`IndiceEconomicoService` (Result Pattern, leitura no `ReadContext`,
  paginação materializada), `IndiceEconomicoController` fino (`api/[controller]`), DTOs `sealed record`.
- Os enumerados ficam como `int?` (Regra 19, §6.2): o legado não tem o 0, que o banco tem e o "Real" usa.
- A conferência de uso na exclusão reaproveita o `ITabelaReferencias` (E5-T09b0b), que passa a aceitar tabelas a
  ignorar: `GLOINDICEECONOMICOVALOR` não conta como uso, porque os valores são do próprio índice.
- O leitor do índice que o GestaoFinanceira já tem (`IndiceEconomicoConsulta`, só leitura) não muda.
- Frontend: `pages/AcessoGlobal/FIndiceEconomico/` (`CadastroBasePage`, config, `schema.ts`, `schema.test.ts`), rota
  `/acesso-global/indiceeconomico` (rotina 36 sem `RotaWeb` no módulo Acesso Global → `MenuService.FormatRota`), título
  "Índice econômico" (`this.Text`).

## 4. Endpoints REST (`/api/IndiceEconomico`, convenção `api/[controller]` do AcessoGlobal)

| Rota | Verbo | Uso |
| :--- | :--- | :--- |
| `/paginado?search=&ativo=&page=&limit=` | GET | lista |
| `/{id}` | GET | detalhe, com `possuiValores` |
| `/` | POST | incluir |
| `/{id}` | PUT | alterar |
| `/{id}` | DELETE | excluir |
| `/enumerados` | GET | as três listas (tipo de índice, tipo de correção, dias não úteis) pela `ORDEM` do banco (Regra 19) |
| `/lookup?texto=` | GET | busca para as outras telas (Item financeiro, Documento) — só ativos |

## 5. Interface Gráfica Frontend (React + MUI)

### 5.1 Lista
Colunas: Id, Descrição, Sigla, Tipo índice, Tipo correção, Ativo. Filtros: texto (descrição ou sigla), ativo.

### 5.2 Formulário (aba Geral)

| Campo | Controle | Regra |
| :--- | :--- | :--- |
| Descrição | texto, até 50 | obrigatório (`required`) |
| Ativo | checkbox | novo = marcado |
| Sigla | texto, até 10 | obrigatório (`required`) |
| Tipo índice | select do banco (pai 102) | novo = Moeda |
| Tipo correção | select do banco (pai 108) | novo = Diária; travado quando o índice já tem valores lançados (UI-I01) |
| Em dias não úteis | select do banco (pai 105) | novo = Usar valor anterior |
| Decimais | número inteiro, 0 a 5 | novo = 0 |

Os selects mostram também "Não informado" quando o registro gravado tem 0 ou nulo (o "Real" do banco de dev tem 0 no
tipo de correção e no modo), sem oferecer essa opção para quem escolhe.

### 5.3 Regras de tela

| ID | Regra | Legado |
| :--- | :--- | :--- |
| UI-I01 | Com valores lançados, o tipo de correção fica travado, com a explicação da VAL-IE-05. | setter `IdTipoCorrecao` + `ValidarTipoCorrecao` (120-135, 272-288) |

## 6. Regras de Negócio e Matriz RTV

| ID | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-IE-01 | Descrição obrigatória, até 50 (NOT NULL) | mensagem padrão de obrigatório / de tamanho | servidor + `required` | unidade + schema |
| VAL-IE-02 | Sigla obrigatória, até 10 (NOT NULL) | mensagem padrão de obrigatório / de tamanho | servidor + `required` | unidade + schema |
| VAL-IE-03 | Decimais de 0 a 5 | "Decimais deve estar entre 0 e 5." (nova: no legado o spin impedia) | servidor + schema | unidade + schema |
| VAL-IE-04 | Cada enumerado existe no `GLOTIPOENUMERADO` com o pai certo (102, 108, 105); 0 ou nulo passa (Regra 19) | "Tipo de índice inválido." / "Tipo de correção inválido." / "Opção de dias não úteis inválida." (novas: no legado o combo impedia) | servidor | unidade |
| VAL-IE-05 | Índice já gravado que tem valores lançados não pode trocar o tipo de correção | "Valor inválido.\r\nPara alterar o tipo de correção deve ser excluído os lançamentos de valor para este índice econômico." (texto do legado: prefixo da `ValorInvalidoException` + `GetItemText(this, 1)`) | servidor | unidade + BancoReal |
| OP-IE-01 | Inclusão: id pelo sequencial `IndiceEconomico` | — | servidor | unidade |
| OP-IE-02 | Alteração: `MOEDASINGULAR`/`MOEDAPLURAL` e `DIASUTEIS` não são tocadas | — | servidor | unidade + BancoReal |
| OP-IE-03 | Exclusão: remove os valores do índice e depois o índice (`ObjectMaster.ExecutarExcluir`); índice usado por outra tabela é recusado (IE-D1) | ver §8 | servidor | unidade + BancoReal |

### 6.1 Sem auditoria
A tabela não tem colunas de usuário, data e hora, e o objeto do legado não grava auditoria.

### 6.2 Enumerados (Regra 19)

| Pai | Banco (`GLOTIPOENUMERADO`, pela `ORDEM`) | Legado | Novo |
| :--- | :--- | :--- | :--- |
| 102 Tipo índice | 103 Indicador, 104 Moeda | `IndiceEconomicoTipo` (os mesmos) | sem `enum`: `int?` |
| 108 Tipo correção | 109 Diária, 110 Mensal | `IndiceTipoCorrecao` (os mesmos) | `enum` do SharedKernel (os mesmos); na entidade, `int?` |
| 105 Dias não úteis | 210 Usar valor do dia, 106 Usar valor anterior, 107 Usar valor posterior | `IndiceModoCorrecao` (os mesmos) | `enum` do SharedKernel (os mesmos); na entidade, `int?` |

Os códigos batem nos três lados, mas o banco usa o **0** ("Não informado", sem pai) no tipo de correção e no modo do
"Real", e o legado não tem o 0. Por isso as colunas ficam `int?` na entidade, as listas vêm do banco e o servidor
confere o código (VAL-IE-04), aceitando 0 e nulo como "não informado".

## 7. Critérios de Aceite

1. Lista, inclusão, alteração e exclusão funcionando sobre `GLOINDICEECONOMICO`, com o id pelo sequencial.
2. O "Real" do banco de dev abre e regrava sem erro, mantendo o 0 nos enumerados e "real"/"reais" na moeda (teste
   BancoReal com rollback).
3. Trocar o tipo de correção de um índice com valores lançados é recusado com a mensagem do legado.
4. Excluir um índice em uso é recusado; um índice só com valores lançados é excluído junto com eles.
5. `schema.test.ts` com um teste por regra; `dotnet build`/`test`, `npm run build`/`test` verdes.

## 8. Pendências, Dúvidas e ajustes

- **IE-D1 — exclusão de índice em uso (aprovado: recusar com mensagem nova):** como no Tipo de documento, conferir as
  FKs antes e recusar com *"Este índice econômico está sendo usado e não pode ser excluído."* Os valores lançados do
  próprio índice não contam como uso: são removidos junto, como o legado fazia.
- **IE-D2 — a tela de valores (aprovado: registrar como RV-27):** a tela `FIndiceEconomicoValor` (rotina 37), que lança
  os valores diários ou mensais, não é FK de nenhum cadastro e fica fora desta tarefa. Proposta: registrar como
  **RV-27**, com o gatilho "antes do primeiro uso real da conversão por índice" (E4/E6). Alternativa: fazer agora, numa
  tarefa logo depois desta.
- **RV-24 (auditoria dos enums):** o leitor `IndiceEconomicoConsulta` do GestaoFinanceira já lê o tipo de correção e o
  modo como `int?`, então o 0 do "Real" não quebra nada. Nada a ajustar nesta tarefa.
- **Listas de pendência:** resolve a **PX-06**. Nenhum item novo na lista RR (a tela não tem rateio).
