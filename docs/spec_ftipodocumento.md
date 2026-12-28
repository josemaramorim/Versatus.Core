# Spec Funcional: Tipo de documento (FTipoDocumento)

> **Tipo:** Spec Funcional — tarefa `E5-T09b0b` (Regra 18, pré-requisito do cadastro de Operação)
> **Módulo dono:** Acesso Global — MOD-02 (`Versatus.AcessoGlobal`); resolve a pendência **PX-02** do MOD-05
> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-28 (TD-B1, TD-D1, TD-D2 e RV-26 como propostos)
> **Padrão de Tela:** **Padrão A — CRUD** (`FTipoDocumento : FBaseCadastro`, rotina 5 "Tipo de documento")
> **Legado (tela):** `cliente/cliente.aplicativo/aplicativo.acesso.global/FTipoDocumento.cs` (268 l)
> **Legado (objeto):** `servidor/objeto de negócio/acesso.global/TipoDocumento.cs` (533 l);
> sequencial: `servidor/objeto de negócio/acesso.global/Sequencial.cs` e `SequencialItem.cs`

---

## 1. Resumo e Objetivo

Cadastro dos tipos de documento financeiro (Nota fiscal, Boleto, Duplicata …). Cada tipo tem descrição, sigla,
disponibilidade (a receber, a pagar, movimento de cartão ou ambos) e a opção **Gerar sequencial**: ligada, o número do
documento financeiro desse tipo é gerado pelo sistema por filial (o `GerarProximoSequencial`, já usado pelo documento
desde a E4-T07a1 e corrigido no PR #85). Esta tela é a que faltava para o incidente que originou a Regra 18: até aqui,
não havia como ligar o sequencial de um tipo pelo sistema novo.

## 2. Mapeamento de Entidades e Banco de Dados

Tabela `GLOTIPODOCUMENTO` (14 linhas no banco de dev, sem trigger), PK `IDGLOTIPODOCUMENTO` pelo sequencial
**`TipoDocumento`** (`GLOSEQUENCIAL` 33, `AutoSequencial("IdTipoDocumento")` do legado; sem `IDENTITY`).

| Coluna | Tipo | Nulo | Propriedade | Observação |
| :--- | :--- | :--- | :--- | :--- |
| `IDGLOTIPODOCUMENTO` | int | não | `IdTipoDocumento` | sequencial |
| `DESCRICAO` | varchar(100) | não | `Descricao` | |
| `SIGLADOCUMENTO` | varchar(5) | não | `SiglaDocumento` | |
| `ATIVO` | smallint | não | `Ativo` | bool ↔ smallint; default do banco 1, do legado `true` |
| `SEQUENCIAL` | smallint | não | `Sequencial` | bool ↔ smallint; "Gerar sequencial" |
| `IDDISPONIBILIDADE` | int | não | `IdDisponibilidade` | enumerado 465 (Regra 19, §6.2); default 468 Ambos |
| `IDGLOUSUARIOINCLUSAO` / `DATAINCLUSAO` / `HORAINCLUSAO` | int / datetime / datetime | sim | auditoria | data e hora do servidor |
| `IDGLOUSUARIOALTERACAO` / `DATAALTERACAO` / `HORAALTERACAO` | int / datetime / datetime | sim | auditoria | |
| `IDGLOSERIEDOCUMENTO` | varchar(5) | sim | **não mapeada** | FK para `GLOSERIEDOCUMENTO`; o objeto e a tela do legado não usam a coluna (nenhum dos 14 tipos a preenche). Fica fora do modelo, e a alteração não a toca. |

**Sequencial do tipo:** com "Gerar sequencial" ligado, existe em `GLOSEQUENCIAL` uma linha `NOMEOBJETO = "Documento" + Id`,
`IDTIPO = 232` (Filial), e cada filial ganha sua linha em `GLOSEQUENCIALITEM` na primeira numeração.

**FKs que apontam para a tabela** (7): `COMTIPODOCUMENTO`, `FINDOCUMENTO`, `GLOOPERACAOMOVIMENTOCARTAO`, `GLOOPERACAOPAGAR`,
`GLOOPERACAORECEBER`, `VENDOCUMENTO`, `VENTIPODOCUMENTO`. No banco de dev só o tipo 9 é usado (3 operações a receber e 3 a pagar).

**Regra 18:** as FKs da tabela são o usuário (exceção já registrada, PX-10) e a série (`IDGLOSERIEDOCUMENTO`, não usada pelo
legado nem mapeada). Nenhuma FK nova sem cadastro.

## 3. Requisitos Arquiteturais & Boas Práticas

- Backend no `Versatus.AcessoGlobal`, no padrão do Histórico padrão: POCO `TipoDocumento`, `TipoDocumentoMapping`
  (Fluent API), `ITipoDocumentoService`/`TipoDocumentoService` (Result Pattern, leitura no `ReadContext`, paginação
  materializada), `TipoDocumentoController` fino (`api/[controller]`), DTOs `sealed record`.
- **Sequencial do tipo na mesma transação da gravação** (TD-B1): o `ISequenciaRepository` do framework ganha
  - `GarantirSequencialAsync(nome, tipo)`: cria a linha de `GLOSEQUENCIAL` se não existir, pelo mesmo caminho que o
    `GetSequencialPai` já usa (id por MAX + 1, o item do "Sequencial" acompanhando);
  - `RemoverSequencialAsync(nome)`: apaga os itens de `GLOSEQUENCIALITEM` e depois a linha de `GLOSEQUENCIAL`, como o
    `ObjectMaster.ExecutarExcluir` do legado (remove as listas filhas antes do pai; a FK é `NO ACTION`).
  Ambos com teste BancoReal com rollback.
- **Conferência de uso na exclusão:** a mesma leitura das FKs em `sys.foreign_keys` feita para o Histórico padrão,
  generalizada para receber a tabela (`HistoricoPadraoReferencias` → um leitor de referências por tabela).
- Frontend: `pages/AcessoGlobal/FTipoDocumento/` (`CadastroBasePage`, config, `schema.ts`, `schema.test.ts`), rota
  `/acesso-global/tipodocumento` (rotina 5 sem `RotaWeb` no módulo Acesso Global → `MenuService.FormatRota`), título
  "Tipo de documento" (`this.Text`).

## 4. Endpoints REST (`/api/TipoDocumento`, convenção `api/[controller]` do AcessoGlobal)

| Rota | Verbo | Uso |
| :--- | :--- | :--- |
| `/paginado?search=&ativo=&idDisponibilidade=&page=&limit=` | GET | lista |
| `/{id}` | GET | detalhe, com `sequencialIniciado` |
| `/` | POST | incluir |
| `/{id}` | PUT | alterar |
| `/{id}` | DELETE | excluir |
| `/disponibilidades` | GET | os filhos do 465 pela `ORDEM` do banco (Regra 19) |
| `/lookup?texto=&idsDisponibilidade=` | GET | busca para a tela de Operação — só ativos |

## 5. Interface Gráfica Frontend (React + MUI)

### 5.1 Lista
Colunas: Id, Descrição, Sigla, Disponibilidade (descrição do enumerado), Gerar sequencial, Ativo. Filtros: texto
(descrição ou sigla), disponibilidade, ativo.

### 5.2 Formulário (aba Geral)

| Campo | Controle | Regra |
| :--- | :--- | :--- |
| Descrição | texto, até 100 | obrigatório (`required`) |
| Ativo | checkbox | novo = marcado |
| Sigla | texto, até 5 | obrigatório (`required`) |
| Gerar sequencial | checkbox | novo = desmarcado; travado quando o sequencial já foi iniciado (UI-T01) |
| Disponibilidade | select da lista do banco (`/disponibilidades`) | obrigatório; novo = Ambos (468) |

### 5.3 Regras de tela

| ID | Regra | Legado |
| :--- | :--- | :--- |
| UI-T01 | Depois de abrir, gravar ou desfazer, se o sequencial do tipo já foi iniciado, "Gerar sequencial" fica desabilitado. | `binderControl_AfterAction` (256-263) |

## 6. Regras de Negócio e Matriz RTV

| ID | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-TD-01 | Descrição obrigatória (NOT NULL) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-TD-02 | Descrição até 100 caracteres | mensagem padrão de tamanho | servidor + `maxLength` | schema |
| VAL-TD-03 | Sigla obrigatória (NOT NULL) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-TD-04 | Sigla até 5 caracteres | mensagem padrão de tamanho | servidor + `maxLength` | schema |
| VAL-TD-05 | A disponibilidade existe no `GLOTIPOENUMERADO` (filho do 465) (Regra 19) | "Disponibilidade inválida." (nova: no legado o combo impedia) | servidor | unidade |
| VAL-TD-06 | Sequencial iniciado não pode ser desligado (TD-D2) | ver §8 | servidor | unidade |
| OP-TD-01 | Inclusão: id pelo sequencial `TipoDocumento` na transação, auditoria de inclusão; com "Gerar sequencial" ligado, cria `GLOSEQUENCIAL` "Documento{Id}" tipo Filial | — | servidor | unidade + BancoReal |
| OP-TD-02 | Alteração: auditoria de alteração; ligar o sequencial cria a linha se não existir; desligar remove a linha e os itens se existirem (`UpdateSequencial`, 110-130) | — | servidor | unidade + BancoReal |
| OP-TD-03 | Exclusão: remove o sequencial do tipo e depois o tipo (`ExecutarExcluir` → `RemoverSequencial`, 101-160); tipo em uso é recusado (TD-D1) | ver §8 | servidor | unidade + BancoReal |
| OP-TD-04 | `sequencialIniciado` = "Gerar sequencial" ligado **e** a primeira linha de `GLOSEQUENCIALITEM` do sequencial tem `NUMERO > 0` (`RetornarSequencialIniciado`, 165-179) | — | servidor | unidade |

### 6.1 Auditoria
Como o Histórico padrão (`OnBeforeExecutarPersistir`, 71-87): na inclusão o usuário, a data e a hora do servidor de
inclusão; na alteração, os de alteração.

### 6.2 Disponibilidade (Regra 19)

| Código | Banco (`GLOTIPOENUMERADO`, pai 465, pela `ORDEM`) | Legado (`DisponibilidadeTipoDocumento`) | Novo (`SharedKernel`) |
| :--- | :--- | :--- | :--- |
| 466 | Receber | `Receber` | `Receber` |
| 467 | Pagar | `Pagar` | `Pagar` |
| 1193 | Movimento de cartão | `MovimentoCartao` | `MovimentoCartao` |
| 468 | Ambos | `Ambos` | `Ambos` |

Os quatro valores batem nos três lados, e os 14 tipos do banco de dev só usam esses códigos. O `enum` continua valendo;
a lista da tela vem do banco (descrição e ordem) e o servidor confere o código na gravação (VAL-TD-05).

## 7. Critérios de Aceite

1. Lista, inclusão, alteração e exclusão funcionando sobre `GLOTIPODOCUMENTO`, com o id pelo sequencial.
2. Ligar "Gerar sequencial" e gravar cria o sequencial do tipo; o documento financeiro desse tipo passa a receber o número.
3. Desligar remove o sequencial; com o sequencial iniciado, o campo vem travado e o servidor recusa.
4. Os 14 tipos do banco de dev abrem e regravam sem erro (teste BancoReal com rollback), sem tocar `IDGLOSERIEDOCUMENTO`.
5. `schema.test.ts` com um teste por regra; `dotnet build`/`test`, `npm run build`/`test` verdes.

## 8. Pendências, Dúvidas e ajustes

- **TD-B1 — sequencial na transação (aprovado):** os dois métodos novos do `ISequenciaRepository` da §3.
  **Ajuste na implementação:** os métodos ficaram numa interface própria do framework, `ISequencialManutencao`
  (`GarantirAsync`, `RemoverAsync` e `IniciadoAsync`), implementada pelo mesmo `SequenciaRepository`; assim os outros
  usos do `ISequenciaRepository` não mudam. A busca da §4 recebe a lista `idsDisponibilidade` (como o lookup do financeiro).
- **TD-D1 — exclusão de tipo em uso (aprovado: recusar com mensagem nova):** no legado, excluir um tipo usado por um
  documento ou operação esbarra numa das 7 FKs e vira erro de banco. Proposta, como no Histórico padrão: conferir antes e
  recusar com *"Este tipo de documento está sendo usado e não pode ser excluído."* Alternativa: deixar o banco recusar e
  traduzir o erro numa mensagem genérica.
- **TD-D2 — desligar um sequencial já iniciado (aprovado: recusar no servidor):** no legado a trava é só da tela (UI-T01).
  Se o pedido chegar com o sequencial desligado, o `UpdateSequencial` remove o sequencial e os números já usados, e a
  numeração recomeça do 1 se for religado. Proposta: o servidor recusa, com a mensagem nova *"O sequencial deste tipo de
  documento já foi iniciado e não pode ser desligado."*, como as outras travas de tela que viraram validação (E4-T07c,
  E5-T04b2). Alternativa: só a trava da tela, como o legado.
- **Dados do banco de dev (só registro, nada muda):**
  - o tipo 7 "Documento (autonumerado)" tem "Gerar sequencial" ligado, mas não tem a linha `Documento7` em `GLOSEQUENCIAL`.
    Isso não quebra nada: a primeira numeração cria a linha (`GetSequencialPai`), e o tipo aparece como não iniciado;
  - existe a linha `Documento13` (`GLOSEQUENCIAL` 140) sem tipo 13 correspondente, sobra de um tipo excluído fora do
    sistema. Proponho registrar como **RV-26**, para revisar com a base de homologação, sem apagar nada agora.
- **Listas de pendência:** resolve a **PX-02**. Nenhum item novo na lista RR (a tela não tem rateio). RV-24 (auditoria
  dos enums): o `DisponibilidadeTipoDocumento` fica conferido nesta tarefa (§6.2).
