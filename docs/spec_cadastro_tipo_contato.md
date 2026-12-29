# Spec — Tipo de contato no cadastro em grade (PX-21)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-29
> **Módulo:** MOD-02 (Acesso Global) · **Pendência:** PX-21 (`specs/modulos/MOD-05/tasks.md`) · **Branch:** `feat/mod-02-tipo-contato`
> **Base:** `docs/spec_cadastro_dinamico.md` v1.0 (componente e padrão do backend da PX-20a)

## 1. Por que

O contato da entidade (`GLOENTIDADECONTATO.IDGLOTIPOCONTATO`) é FK para `GLOTIPOCONTATO`. Pela Regra 18, o cadastro
do Tipo de contato vem antes de os contatos da Entidade ficarem editáveis (RV-38).

## 2. Legado

- **Classe:** `acesso.global/TipoContato.cs` (264 linhas). Só tem Descrição (`FormGrade(0, "Descrição", true)`) e
  Ativo. A única regra própria é a auditoria em `OnBeforeExecutarPersistir` (linhas 59-75). Não tem validação própria.
- **Tela:** não tem tela própria. É a rotina **80** (`GLOROTINA`: "Tipo contato", tipo 136 = cadastro dinâmico,
  objeto `ITipoContato`), montada pelo legado a partir do FormGrade, como o Tipo de logradouro (rotina 19).
- **Sequencial:** `TipoContato` (`GLOSEQUENCIAL` 54).

## 3. Conferência da Regra 22 — cabe no cadastro em grade

| Item do legado | No cadastro em grade |
| :--- | :--- |
| Campo Descrição (principal) | `campoPrincipal`, texto 30, obrigatório |
| Ativo | `temAtivo` |
| Lista, Novo, Alterar, Excluir | as do componente |
| Regra de tela própria | nenhuma |

Já é um cadastro em grade no legado. Não precisa de nenhuma extensão.

## 4. Banco (`GLOTIPOCONTATO`, conferido em `INFORMATION_SCHEMA`)

| Coluna | Tipo | Nulo |
| :--- | :--- | :--- |
| IDGLOTIPOCONTATO | int (PK) | não |
| DESCRICAO | varchar(30) | não |
| ATIVO | smallint (default 0) | não |
| IDGLOUSUARIOINCLUSAO, DATAINCLUSAO, HORAINCLUSAO | int, datetime, datetime | sim |
| IDGLOUSUARIOALTERACAO, DATAALTERACAO, HORAALTERACAO | int, datetime, datetime | sim |

No banco de dev a tabela está vazia, e `GLOENTIDADECONTATO` também. A única FK que aponta para a tabela é
`GLOENTIDADECONTATO.IDGLOTIPOCONTATO`.

## 5. Regras (Matriz RTV)

| Id | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-TC-01 | Descrição obrigatória (NOT NULL; campo principal) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-CD-01 | Descrição maior que 30 | mensagem padrão de tamanho | servidor + `maxLength` | unidade |
| OP-TC-01 | Auditoria: usuário, data e hora de inclusão e de alteração (`OnBeforeExecutarPersistir`) | — | servidor | unidade |
| OP-CD-01 | Exclusão de registro em uso (FK do banco, erro 547) | `Este registro está sendo usado e não pode ser excluído.` | servidor | BancoReal com rollback |

## 6. O que entra

- **Backend:**
  - entidade `TipoContato` (POCO) e mapping Fluent API;
  - `DbSet` nos dois contextos;
  - `TipoContatoService`: lista paginada, por id, lookup, incluir, alterar, excluir, com id pelo sequencial `TipoContato`;
  - controller `api/TipoContato`.
  - É o mesmo padrão do `TipoLogradouroService`.
- **Front:** `pages/AcessoGlobal/FTipoContato` (descrição + tela), na rota `/acesso-global/itipocontato`. A rota segue
  o mesmo `MenuService.FormatRota` da rotina 19, que deu `/acesso-global/itipologradouro`.
- **Lookup (Regra 20):** o tipo `tipoContato` entra no catálogo, com botão Info. O contato da Entidade passa a usá-lo
  no RV-38.

## 7. Parâmetros (Regra 21)

Conferido no legado: `TipoContato.cs` não lê nenhum `Parametros.X`. Nada entra na matriz PAR.

## 8. Pronto quando

1. Lista, inclusão, alteração e exclusão funcionando, com id pelo sequencial.
2. Testes de unidade das regras da §5. Testes BancoReal com rollback para o mapeamento, o sequencial e a exclusão em
   uso.
3. `dotnet build` sem erro nem aviso novo; `dotnet test`, `npm run build` e `npx vitest run` passando.
