# Spec — Tipo específico de entidade no cadastro em grade (PX-23)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-29 (TE-D1 a TE-D4 como propostas)
> **Módulo:** MOD-02 (Acesso Global) · **Pendência:** PX-23 (`specs/modulos/MOD-05/tasks.md`) · **Branch:** `feat/mod-02-tipo-especifico`
> **Base:** `docs/spec_cadastro_dinamico.md` v1.0 (componente e padrão do backend da PX-20a)

## 1. Por que

`GLOENTIDADE.IDGLOTIPOESPECIFICOENTIDADE` é FK opcional para `GLOTIPOESPECIFICOENTIDADE`. O campo saiu da tela da
Entidade até existir o cadastro (EP-07). Pela Regra 18, o cadastro do Tipo específico vem antes de o campo voltar
para a Entidade.

## 2. Legado

- **Classe:** `acesso.global/TipoEspecificoEntidade.cs` (307 linhas). Propriedades: Descrição, Ativo, Disponível pessoa
  (`FisicaJuridica`, enum `EntidadeFisicaJuridica`) e Sugerir física do tipo jurídica
  (`AutoMarcarEntidadeFisicaJuridica`). Não tem `Validate` próprio. Regras:
  - `OnBeforeExecutarPersistir` (linhas 66-82): a auditoria;
  - o construtor marca Ativo (linha 39); o "Sugerir" começa desmarcado e o "Disponível pessoa" começa sem valor (0);
  - o setter de `FisicaJuridica` (linhas 253-265): escolher Jurídica desmarca o "Sugerir".
- **Tela:** `FTipoEspecificoEntidade` (`FBaseCadastro`, 66 + 194 linhas), título "Tipo específico entidade". Campos:
  Descrição (campo padrão do `FBaseCadastro`), Ativo, "Disponível pessoa" (combo do enum, sem digitação) e
  "Sugerir física do tipo jurídica ?". O "Sugerir" só aparece quando "Disponível pessoa" é Física
  (`LigarControleFisicaJuridica`, ao carregar, incluir, desfazer, excluir e ao trocar o "Disponível pessoa").
  É a rotina **417** (`GLOROTINA`, tipo 79, objeto `FTipoEspecificoEntidade`).
- **Sequencial:** `AutoSequencial("IdTipoEspecificoEntidade")`. Ainda não há linha em `GLOSEQUENCIAL`: o legado e o
  `GeradorSequencialService` criam a linha na primeira inclusão.
- **Uso na Entidade** (fica para o RV-39, ver TE-D3): a busca da Entidade só traz tipos do mesmo "Disponível pessoa"
  da entidade (`GetExtraFilter`); o tipo padrão vem dos parâmetros PAR-48/49; o "Sugerir" marca a física do tipo
  jurídica (`SetEntidadeFisicaJuridicaTipoEspecifico`); PAR-52..54 dizem se o campo é obrigatório.

## 3. Conferência da Regra 22 — cabe no cadastro em grade, com duas extensões genéricas

| Item da tela `FTipoEspecificoEntidade` | No cadastro em grade |
| :--- | :--- |
| Descrição (campo padrão do `FBaseCadastro`) | `campoPrincipal`, texto 100, obrigatório |
| Ativo | `temAtivo` |
| Disponível pessoa (combo do enum `EntidadeFisicaJuridica`) | **extensão E5**: campo enumerado (lista fixa de opções) |
| Sugerir física do tipo jurídica ? (só quando Física) | campo booleano + **extensão E6**: campo visível por condição |
| Escolher Jurídica desmarca o "Sugerir" | `aoAlterar` (extensão E3, que já existe) |
| Lista (busca padrão: Id, Descrição, Ativo) | colunas Id, Descrição, Disponível pessoa e Ativo |
| Novo, Alterar, Excluir | as do componente |

As duas extensões são genéricas e vão servir a outros cadastros: o campo enumerado a qualquer coluna de enum (Regra
19), e a visibilidade por condição a qualquer campo que o legado esconde. São duas extensões usadas por um cadastro só,
dentro do limite da Regra 22. **Peço a sua aprovação para fazer o Tipo específico no cadastro em grade, com E5 e E6.**

## 4. Banco (`GLOTIPOESPECIFICOENTIDADE`, conferido em `INFORMATION_SCHEMA`)

| Coluna | Tipo | Nulo |
| :--- | :--- | :--- |
| IDGLOTIPOESPECIFICOENTIDADE | int (PK) | não |
| DESCRICAO | varchar(100) | não |
| ATIVO | smallint (default 1) | não |
| AUTOMARCARENTIDADEFISICAJURIDICA | smallint (default 1) | não |
| IDFISICAJURIDICA | int (FK `GLOTIPOENUMERADO`) | não |
| IDGLOUSUARIOINCLUSAO, DATAINCLUSAO, HORAINCLUSAO | int (FK `GLOUSUARIO`), datetime, datetime | sim |
| IDGLOUSUARIOALTERACAO, DATAALTERACAO, HORAALTERACAO | int (FK `GLOUSUARIO`), datetime, datetime | sim |

No banco de dev:
- **Registros:** nenhum. Nenhuma entidade usa o campo.
- **Uso:** só `GLOENTIDADE.IDGLOTIPOESPECIFICOENTIDADE` aponta para a tabela.
- **Regra 19:** `GLOTIPOENUMERADO` 1 ("Entidade fisica/juridica") tem só os filhos 2 (Física) e 3 (Jurídica), iguais
  ao enum do legado e ao `EntidadeTipoPessoa` que já existe no sistema novo (DEC-007). A coluna usa o enum.

## 5. Regras (Matriz RTV) — mensagens exatas do legado

| Id | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-TE-01 | Descrição obrigatória (NOT NULL) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-CD-01 | Descrição maior que 100 | mensagem padrão de tamanho | servidor + `maxLength` | unidade |
| VAL-TE-02 | Disponível pessoa obrigatório, só 2 ou 3 (TE-D2) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| OP-TE-01 | Auditoria: usuário, data e hora de inclusão e de alteração | — | servidor | unidade |
| OP-TE-02 | Novo registro: Ativo marcado, "Sugerir" desmarcado, "Disponível pessoa" vazio | — | tela | schema |
| OP-TE-03 | Disponível pessoa = Jurídica desmarca o "Sugerir" (setter) | — | tela + servidor | unidade + schema |
| OP-TE-04 | "Sugerir" só aparece quando Disponível pessoa = Física | — | tela | schema |
| OP-CD-01 | Exclusão de registro em uso (FK do banco, erro 547) | `Este registro está sendo usado e não pode ser excluído.` | servidor | BancoReal com rollback |

## 6. Decisões para o usuário

**TE-D1 — Regra 22.** Cadastro em grade com as extensões E5 e E6 (§3). A alternativa é uma tela própria.

**TE-D2 — "Disponível pessoa" vazio.** No legado, o combo começa sem valor e a coluna é NOT NULL com FK para
`GLOTIPOENUMERADO`. Gravar assim falha no banco. Proponho recusar antes, com a mensagem padrão de obrigatório, e
recusar também qualquer valor diferente de 2 e 3 (Regra 19). É o que você decidiu para a condição de pagamento 0 do
documento (DÚVIDA-E4-5).

**TE-D3 — o campo na Entidade e os parâmetros PAR-48, 49, 52, 53 e 54.** Este cadastro não lê nenhum parâmetro. Quem
lê é a Entidade, ao usar o campo. Proponho que o campo volte para a Entidade no RV-39, junto com os outros Dados
gerais, com as regras do §2 (busca filtrada pelo "Disponível pessoa", tipo padrão, "Sugerir" e obrigatoriedade) e os
testes dos cinco parâmetros. Até lá eles continuam como lacunas, com o gatilho trocado de PX-23 para RV-39. Para isso,
o lookup deste cadastro já aceita o filtro `fisicaJuridica`.

**TE-D4 — o que o Lookup mostra.** A Descrição, como na busca do legado, com busca pela descrição ou pelo id.

## 7. O que entra

- **Backend:**
  - entidade `TipoEspecificoEntidade` (POCO, `FisicaJuridica` como `EntidadeTipoPessoa`) e mapping Fluent API;
  - `DbSet` nos dois contextos;
  - `TipoEspecificoEntidadeService`: lista paginada (busca pela descrição), por id, lookup (TE-D4, com filtro opcional
    `fisicaJuridica`), incluir, alterar e excluir, com id pelo sequencial `TipoEspecificoEntidade`;
  - controller `api/TipoEspecificoEntidade`.
- **Componente (genérico):** E5 `tipo: 'enumerado'` com `opcoes: { valor, rotulo }[]` (Select na edição, rótulo na
  lista) e E6 `visivel?: (registro) => boolean`, com testes de unidade em `logica.test.ts`. A spec do cadastro em grade
  ganha as duas extensões na lista.
- **Front:** `pages/AcessoGlobal/FTipoEspecificoEntidade` (descrição + tela), na rota
  `/acesso-global/tipoespecificoentidade` (`MenuService.FormatRota` da rotina 417).
- **Lookup (Regra 20):** o tipo `tipoEspecificoEntidade` entra no catálogo, com botão Info. A Entidade passa a usá-lo
  no RV-39.

## 8. Parâmetros (Regra 21)

Conferido no legado: `TipoEspecificoEntidade.cs` e `FTipoEspecificoEntidade.cs` não leem nenhum `Parametros.X`. Os
parâmetros PAR-48, 49, 52, 53 e 54 são da Entidade e ficam para o RV-39 (TE-D3).

## 9. Pronto quando

1. Lista, inclusão, alteração e exclusão funcionando, com id pelo sequencial.
2. Testes de unidade das regras da §5 e das extensões E5 e E6. Testes BancoReal com rollback para o mapeamento, o
   sequencial (criado na primeira inclusão), o CRUD e a exclusão em uso.
3. `dotnet build` sem erro nem aviso novo; `dotnet test`, `npm run build` e `npx vitest run` passando.
