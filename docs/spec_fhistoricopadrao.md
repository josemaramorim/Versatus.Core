# Spec Funcional: Histórico padrão (FHistoricoPadrao)

> **Tipo:** Spec Funcional — tarefa `E5-T09b0a` (Regra 18, pré-requisito do cadastro de Operação)
> **Módulo dono:** Acesso Global — MOD-02 (`Versatus.AcessoGlobal`); resolve a pendência **PX-05** do MOD-05
> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-28 (HP-B1, HP-D1 e HP-D2 como propostos; Regra 19 aplicada)
> **Padrão de Tela:** **Padrão A — CRUD** (`FHistoricoPadrao : FBaseCadastro`, rotina 27 "Histórico padrão")
> **Legado (tela):** `cliente/cliente.aplicativo/aplicativo.acesso.global/FHistoricoPadrao.cs` (398 l)
> **Legado (objeto):** `servidor/objeto de negócio/acesso.global/HistoricoPadrao.cs` (428 l);
> catálogo de campos: `servidor/servidor.factory/AcessoGlobalFactory.cs` (`GetHistoricoProcessos` / `GetHistoricoProp`, 1560-1614)
> e o `HistoricoPropriedades()` de cada classe `IObjetoHistorico`

---

## 1. Resumo e Objetivo

Cadastro dos textos de histórico padrão usados pelas operações e pelos itens financeiros. Cada histórico tem uma
descrição, um **processo** e um texto com marcações entre chaves (`{Entidade}`, `{Numero}` …). Na gravação de um
documento, movimento, liquidação etc. do processo, as marcações são trocadas pelos valores do registro
(`HistoricoPadrao.GerarHistorico`, já migrado em `HistoricoPadraoCalculo` na E4). A tela ajuda a montar o texto: ao
escolher o processo, o combo **Campo disponível** lista as marcações aceitas e o botão **>** insere a escolhida no
ponto do cursor.

## 2. Mapeamento de Entidades e Banco de Dados

Tabela `GLOHISTORICOPADRAO` (47 linhas no banco de dev, sem trigger), PK `IDGLOHISTORICOPADRAO` pelo sequencial
**`HistoricoPadrao`** (`GLOSEQUENCIAL` 32, `AutoSequencial` do legado; sem `IDENTITY`).

| Coluna | Tipo | Nulo | Propriedade | Observação |
| :--- | :--- | :--- | :--- | :--- |
| `IDGLOHISTORICOPADRAO` | int | não | `IdHistoricoPadrao` | sequencial |
| `IDPROCESSO` | int | sim | `IdProcesso` (`int?`, **não** o `enum`, Regra 19) | FK `GLOTIPOENUMERADO` (pai 129, 64 processos); `0` = "Não informado" (9 linhas usam) |
| `DESCRICAO` | varchar(100) | não | `Descricao` | |
| `TEXTOPADRAO` | text | sim | `TextoPadrao` | |
| `ATIVO` | smallint | não (default 1) | `Ativo` | novo = ativo |
| `IDGLOUSUARIOINCLUSAO`, `DATAINCLUSAO`, `HORAINCLUSAO` | int / datetime | sim | auditoria | preenchidos na inclusão |
| `IDGLOUSUARIOALTERACAO`, `DATAALTERACAO`, `HORAALTERACAO` | int / datetime | sim | auditoria | preenchidos na alteração |

**Regra 19 — conferência do enumerado `IDPROCESSO`:** o banco tem 64 processos (pai 129) mais o `0`; o `enum
ProcessoOrigem` do sistema novo tem 62. Só no banco: **0** (Não informado), **723** (Projeção de fluxo de caixa, comentado
no `enum` do legado) e **1490** (Referência documento fiscal, ausente do `enum` do legado). Os 62 restantes têm o mesmo
número no banco, no legado e no novo. Por isso a coluna é `int?`, o select da tela vem do banco e o servidor confere o
código (VAL-HP-04). Os 15 processos do catálogo (§6.1) existem no banco. Nos 47 históricos de dev, os processos usados
são 0, 130, 131, 132, 133, 135, 196, 294, 296, 469 e 500; todas as marcações gravadas estão no catálogo. A Reversão (294)
herda `HistoricoProcesso()` = 132 da `OperacaoDocumentoBase` e não tem campos próprios; o histórico 9 (294) não tem
marcação.

FKs da tabela (Regra 18): `GLOTIPOENUMERADO` (enumerado do sistema, sem cadastro) e `GLOUSUARIO` (exceção PX-10,
RV-12). **Nenhuma FK nova sem cadastro.** É referenciada por 22 colunas (`FINITEMFINANCEIROOPERACAO` e 21 de
`GLOOPERACAO*`).

## 3. Requisitos Arquiteturais & Boas Práticas

- Backend no `Versatus.AcessoGlobal`, no padrão da Condição de pagamento: POCO `Domain/.../HistoricoPadrao.cs`,
  `HistoricoPadraoMapping` (Fluent API), `IHistoricoPadraoService`/`HistoricoPadraoService` (Result Pattern, leitura no
  `ReadContext`, paginação materializada), `HistoricoPadraoController` fino, DTOs `sealed record`.
- **Catálogo de campos por processo** (HP-B1): o legado descobre em tempo de execução as classes `IObjetoHistorico`. No
  novo, uma tabela estática `HistoricoPadraoCatalogo` no AcessoGlobal, **transcrita** do `HistoricoPropriedades()` de cada
  classe (tabela da §6.1), com teste que confere cada lista contra o legado. As listas que o GestaoFinanceira já tem
  (`MovimentoFinanceiroService.PropriedadesHistorico` etc.) continuam onde estão; o catálogo é a fonte da tela e da
  validação.
- Frontend: `pages/AcessoGlobal/FHistoricoPadrao/` (`CadastroBasePage`, config, `schema.ts`, `schema.test.ts`), rota
  `/acesso-global/historicopadrao` (rotina 27 sem `RotaWeb` no módulo Acesso Global → `MenuService.FormatRota`), título
  "Histórico padrão" (`this.Text`).

## 4. Endpoints REST (`/api/HistoricoPadrao`, convenção `api/[controller]` do AcessoGlobal)

| Rota | Verbo | Uso |
| :--- | :--- | :--- |
| `/paginado?search=&ativo=&idProcesso=&page=&limit=` | GET | lista (`idProcesso=0` inclui os nulos) |
| `/{id}` | GET | detalhe |
| `/` | POST | incluir |
| `/{id}` | PUT | alterar |
| `/{id}` | DELETE | excluir |
| `/processos` | GET | o 0 e os filhos do 129 pela `ORDEM` do banco, cada um com os campos do catálogo (Regra 19) |
| `/campos?idProcesso=` | GET | campos disponíveis do processo (catálogo HP-B1; lista vazia se o processo não tem) |
| `/lookup?texto=&idProcesso=` | GET | busca para as outras telas (Operação, Item financeiro) — só ativos |

## 5. Interface Gráfica Frontend (React + MUI)

### 5.1 Lista
Colunas: Id, Descrição, Processo (descrição do enumerado), Ativo. Filtros: texto (descrição), processo, ativo.

### 5.2 Formulário (aba Geral)

| Campo | Controle | Regra |
| :--- | :--- | :--- |
| Descrição | texto, até 100 | obrigatório (`required`) |
| Ativo | checkbox | novo = marcado |
| Processo | select dos 64 processos (`GLOTIPOENUMERADO` pai 129), com "Não informado" | trocar o processo **limpa o texto** (UI-H01) |
| Campo disponível | select dos campos do processo (`/campos`) | habilitado junto com o texto; seleciona o primeiro (UI-H02) |
| **>** | botão | insere `{campo}` no cursor do texto e devolve o foco ao texto (UI-H03) |
| Histórico | texto multilinha | marcações conferidas na gravação (VAL-HP-01) |

### 5.3 Regras de tela

| ID | Regra | Legado |
| :--- | :--- | :--- |
| UI-H01 | Trocar o processo limpa o texto (`TextoPadrao = null`). | setter `IdProcesso` (306-321) |
| UI-H02 | O combo de campos lista só os do processo escolhido e seleciona o primeiro; sem processo, fica vazio. | `comboBoxProcesso_SelectedIndexChanged` (353) |
| UI-H03 | **>** insere `"{" + campo + "}"` na posição do cursor e posiciona o cursor depois da marcação. | `buttonAdcionarCampo_Click` (331) |
| UI-H04 | Campo e botão ficam habilitados só quando o texto está editável. | `binderControl_StateChanged` (347) |

## 6. Regras de Negócio e Matriz RTV

| ID | Regra | Mensagem (exata) | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-HP-01 | Cada `{marcação}` do texto tem de ser um campo do processo (sem diferenciar maiúsculas); com processo 0, qualquer marcação é inválida. Texto vazio passa. | "A propriedade {0} não é válida para a regra do Histórico Padrão." (`{0}` = a marcação com as chaves) | servidor | unidade |
| VAL-HP-02 | Descrição obrigatória (coluna NOT NULL, campo obrigatório do `FBaseCadastro`) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-HP-03 | Descrição até 100 caracteres | mensagem padrão de tamanho | servidor + `maxLength` | schema |
| VAL-HP-04 | O processo informado existe no `GLOTIPOENUMERADO` (filho do 129, ou `0`); nulo passa (Regra 19) | "Processo inválido." (nova: no legado o combo impedia) | servidor | unidade |
| OP-HP-01 | Inclusão: sequencial `HistoricoPadrao` na transação, auditoria de inclusão (usuário, data e hora do servidor) | — | servidor | unidade + BancoReal |
| OP-HP-02 | Alteração: auditoria de alteração | — | servidor | unidade |
| OP-HP-03 | Exclusão de histórico usado por operação ou item financeiro (HP-D1) | ver §8 | servidor | unidade |

### 6.1 Catálogo de campos por processo (transcrito do legado)

| Processo (id) | Classe do legado | Campos |
| :--- | :--- | :--- |
| Documento pagar/receber (133) | `DocumentoFinanceiroBase` (`Documento`) | Entidade, EntidadeRazao, EntidadeNomeRazao, TipoDocumento, Numero, DataEmissao, ValorTotal |
| Liquidação pagar/receber (132) | `OperacaoDocumentoBase` (`Liquidacao`, `Reversao`) | DataLiquidacao, ValorLiquidar, Parcelas, ParcelasDe, Entidade, EntidadeRazao, EntidadeNomeRazao, Vencimento |
| Estorno liquidação (296) | `LiquidacaoEstorno` | DataEstorno, IdLiquidacao, Parcelas, ParcelasDe, Entidade, EntidadeRazao, EntidadeNomeRazao, Vencimento, ValorLiquidar |
| Lançamento caixa/banco (196) | `MovimentoFinanceiro` | DataMovimento, Documento, Entidade, EntidadeRazao, EntidadeNomeRazao, CaixaBanco |
| Mov. cheque emitido (500) | `ChequeEmitidoMovto` | ContaBancaria, Cheque, DataEmissao, DataVencimento, Nominal, DataMovimento, Entidade, EntidadeRazao, EntidadeNomeRazao |
| Mov. cheque recebido (135) | `ChequeRecebidoMovto` | Banco, Agencia, Conta, Cheque, DataEmissao, DataVencimento, Titular, DataMovimento |
| Venda (130) | `DocumentoVenda` | Entidade, EntidadeRazao, EntidadeNomeRazao, DataEmissao, NumeroDocumento, IdDocumentoVenda |
| Compra (131) | `Recebimento` | Entidade, EntidadeRazao, EntidadeNomeRazao, DataEmissao, DataEntrada, NumeroDocumento, IdDocumentoCompra |
| Cancelamento venda/compra (469) | `CancelamentoDist` (`DevolucaoVenda` …) | IdDistribuicao, IdDevolucao, DataDevolucao |
| Movimento estoque (335) | `MovimentoEstoque` | Datamovimento, Numerodocumento, Tipomovimento |
| Fechamento folha (583) | `FolhaFechamento` | Folha, Competencia |
| Transporte (1491) | `CTeDocumento` | TomadorIdNome, TomadorIdRazao, TomadorIdNomeRazao, DataEmissao, NumeroDocumento, IdCTeDocumento |
| Cancelamento transporte (1776) | `CTeDocumentoCancelamento` | IdCTeDocumento, IdCTeCancelamento, DataCancelamento |
| Nota fiscal serviço (1850) | `NFSeDocumento` | TomadorNome, TomadorRazao, TomadorNomeRazao, DataEmissao, NumeroDocumento, IdNFSeDocumento |
| Despesa veículo frota (878) / garagem (1438) | `VeiculoMovtoFinanceiro` (herda do documento) | os do Documento (HP-D2) |

Os nomes ficam **exatamente** como no legado (inclusive `Datamovimento`, `Numerodocumento`, `Tipomovimento` em
minúsculas): são as chaves que já estão gravadas nos textos dos clientes.

## 7. Critérios de Aceite

1. Lista, inclusão, alteração e exclusão funcionando sobre `GLOHISTORICOPADRAO`, com o id pelo sequencial.
2. Escolher o processo lista os campos da §6.1 e limpa o texto; **>** insere a marcação no cursor.
3. Gravar com marcação que não é do processo recusa com a mensagem do legado.
4. Os 47 históricos do banco de dev abrem e regravam sem erro (teste BancoReal com rollback, conferindo todas as
   marcações gravadas contra o catálogo).
5. `schema.test.ts` com um teste por regra; `dotnet build`/`test`, `npm run build`/`test` verdes.

## 8. Pendências, Dúvidas e ajustes

- **HP-B1 (aprovado):** catálogo estático transcrito do legado, no lugar da descoberta por reflexão (§3, §6.1).
- **HP-D1 — exclusão de histórico em uso (aprovado: recusar com a mensagem nova):** no legado, excluir um histórico usado por uma operação ou item
  financeiro esbarra numa das 22 FKs e vira erro de banco. Proposta: conferir as referências antes e recusar com uma
  mensagem nova, como na exclusão do documento (E4-T07b): *"Este histórico padrão está sendo usado e não pode ser
  excluído."* Alternativa: deixar o banco recusar e traduzir o erro numa mensagem genérica.
- **HP-D2 — frota (aprovado: os dois processos):** o processo das despesas de veículo depende do tipo do movimento (frota 878 ou garagem
  1438); na descoberta do legado, a instância vazia registra só um dos dois. Proposta: os dois processos com os campos do
  Documento, já que a classe é a mesma. Alternativa: só o que o legado registraria (frota, 878).
- **Fora do escopo:** nenhum item novo para a lista RV.
