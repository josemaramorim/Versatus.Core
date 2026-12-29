# Spec — Natureza jurídica e Grau de instrução no cadastro em grade (PX-24 e PX-25)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-29 (Regra 22 com E7 e E8; NJ-D1, NJ-D2 e GI-D1 como propostas)
> **Módulo:** MOD-02 (Acesso Global) · **Pendências:** PX-24 e PX-25 (`specs/modulos/MOD-05/tasks.md`) · **Branch:** `feat/mod-02-natureza-grau`
> **Base:** `docs/spec_cadastro_dinamico.md` v1.0 (componente e padrão do backend da PX-20a)

## 1. Por que

Os Dados gerais da Entidade (RV-39) têm duas FKs sem cadastro no sistema novo:
- `GLOENTIDADE.IDGLONATUREZAJURIDICA` → `GLONATUREZAJURIDICA` (natureza jurídica);
- `GLOENTIDADEFISICA.IDRHGRAUINSTRUCAO` → `RHGRAUINSTRUCAO` (grau de instrução).

Pela Regra 18, os dois cadastros vêm antes. Foram registrados como PX-24 e PX-25 em 2026-12-29.

## 2. Legado

### 2.1 Natureza jurídica

- **Classe (snapshot):** `acesso.global/NaturezaJuridica.cs` (300 linhas), cadastro em grade
  (`FormGrade("Natureza Jurídica")`). Campos na grade: Descrição (`FormGrade(0, ..., true)`) e "Tipo natureza"
  (`FormGrade(1)`, enum `IndicadorNaturezaJuridica`). A Classificação existe na classe, mas não está na grade. Não tem
  `Validate` próprio. Regras: a auditoria (`OnBeforeExecutarPersistir`, linhas 63-79) e Ativo marcado no construtor.
- **O banco é de uma versão mais nova do legado, que não temos.**
  - A rotina **16** (`GLOROTINA`, tipo 79) aponta para uma tela `FNaturezaJuridica`, que não existe no snapshot.
  - O "Tipo natureza" ganhou os valores 2046 (Entidade governamental) e 2047 (Outros).
  - Há uma coluna nova, `IDTIPOENTEGOVERNAMENTAL` (Tipo ente governamental: União, Estado, Distrito Federal,
    Município).
  - Os registros foram atualizados em 25/08/2025.

  Decisão do usuário (2026-12-29): seguir o snapshot e o banco, e conferir com a tela nova quando ela aparecer (RV, §7).
- **Sequencial:** `NaturezaJuridica` (`GLOSEQUENCIAL` 18) = 118 = maior id.

### 2.2 Grau de instrução

- **Classe:** `Gestao.RH/GrauInstrucao.cs` (285 linhas), cadastro em grade (`FormGrade("Grau de instrução")`). Campos
  na grade: Descrição (`FormGrade(0, ..., true)`) e "Cód. grau inst." (`FormGrade(1)`, inteiro). Não tem `Validate`
  próprio. Regras: a auditoria (linhas 61-77) e Ativo marcado no construtor.
- **Rotina:** **142** (tipo 136, cadastro dinâmico `IGrauInstrucao`), rota do menu `/acesso-global/igrauinstrucao`.
- **Sequencial:** `GrauInstrucao`. Ainda não há linha em `GLOSEQUENCIAL`: a linha é criada na primeira inclusão.

## 3. Conferência da Regra 22

| Item | No cadastro em grade |
| :--- | :--- |
| Natureza: Descrição | `campoPrincipal`, texto 100, obrigatório |
| Natureza: Classificação | texto 5, opcional (está em todos os registros do banco) |
| Natureza: Tipo natureza | enumerado (E5), obrigatório, com a lista do banco: **extensão E7** |
| Natureza: Tipo ente governamental | enumerado (E5) com a lista do banco (E7); só aparece e só é obrigatório quando o tipo é 2046 (E6) |
| Natureza: trocar o tipo para outro que não 2046 limpa o ente | `aoAlterar` (E3, que já existe) |
| Grau: Descrição | `campoPrincipal`, texto 50, obrigatório |
| Grau: Cód. grau inst. | **extensão E8**: campo inteiro, obrigatório, começa em 0 |
| Ativo, Novo, Alterar, Excluir | os do componente |

As duas extensões novas são genéricas:
- **E7 (opções do banco):** o enumerado leva o id do pai no `GLOTIPOENUMERADO` (`opcoesDoBanco: 920`) em vez da lista
  fixa, e a tela busca as opções em `GET api/TipoEnumerado/{idPai}`, que já existe. É o que a Regra 19 pede quando o
  banco tem valores que o enum não tem.
- **E8 (campo inteiro):** só aceita dígitos e vai ao servidor como número.

Cada cadastro usa uma extensão nova só sua, dentro do limite da Regra 22. **Peço a sua aprovação para fazer os dois no
cadastro em grade, com E7 e E8.**

## 4. Banco (conferido em `INFORMATION_SCHEMA`)

**`GLONATUREZAJURIDICA`** (108 registros, 107 sem repetir a classificação; 1 entidade usa a natureza):

| Coluna | Tipo | Nulo |
| :--- | :--- | :--- |
| IDGLONATUREZAJURIDICA | int (PK) | não |
| DESCRICAO | varchar(100) | não |
| CLASSIFICACAO | varchar(5) | sim |
| ATIVO | smallint | não |
| IDINDICADORNATUREZAJURIDICA | int (FK `GLOTIPOENUMERADO`) | não |
| IDTIPOENTEGOVERNAMENTAL | int (FK `GLOTIPOENUMERADO`) | sim |
| auditoria (usuário, data e hora de inclusão e de alteração) | int, datetime | sim |

- **Regra 19:**
  - "Tipo natureza" (pai 920) tem 921, 922, 923, 2046 e 2047 no banco, e o enum do snapshot só tem 921 a 923 → a
    coluna é `int`, a lista vem do banco e o servidor confere o código;
  - "Tipo ente governamental" (pai 2041) tem 2042 a 2045 e não tem enum no snapshot → mesma solução.
- **Dados:** 921 (28), 922 (2), 2046 (48), 2047 (30). O ente está preenchido nos 48 do tipo 2046 e vazio em todos os
  outros.

**`RHGRAUINSTRUCAO`** (vazia; nenhuma entidade física usa):

| Coluna | Tipo | Nulo |
| :--- | :--- | :--- |
| IDRHGRAUINSTRUCAO | int (PK) | não |
| DESCRICAO | varchar(50) | não |
| CODIGOGRAUINSTRUCAO | int | não |
| ATIVO | smallint | não |
| auditoria | int, datetime | sim |

## 5. Regras (Matriz RTV)

| Id | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-NJ-01 | Descrição obrigatória | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-CD-01 | Texto maior que a coluna (Descrição 100, Classificação 5) | mensagem padrão de tamanho | servidor + `maxLength` | unidade |
| VAL-NJ-02 | Tipo natureza obrigatório e um dos filhos de 920 no `GLOTIPOENUMERADO` (Regra 19) | mensagem padrão de obrigatório | servidor + tela | unidade + schema |
| VAL-NJ-03 | Tipo 2046: ente obrigatório e um dos filhos de 2041. Outro tipo: o ente é gravado vazio (NJ-D1) | mensagem padrão de obrigatório | servidor + tela | unidade + schema |
| VAL-GI-01 | Descrição obrigatória | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-CD-01 | Descrição maior que 50 | mensagem padrão de tamanho | servidor + `maxLength` | unidade |
| VAL-GI-02 | Cód. grau inst. obrigatório (coluna NOT NULL; vazio na tela vale 0, como no legado) | mensagem padrão de obrigatório | tela | schema |
| OP-NJ-01, OP-GI-01 | Auditoria: usuário, data e hora de inclusão e de alteração | — | servidor | unidade |
| OP-NJ-02, OP-GI-02 | Novo registro já marcado como Ativo (construtor) | — | tela | schema |
| OP-CD-01 | Exclusão de registro em uso (FK do banco, erro 547) | `Este registro está sendo usado e não pode ser excluído.` | servidor | BancoReal com rollback |

## 6. Decisões para o usuário

**NJ-D1 — o Tipo ente governamental.** A regra do ente é tirada só do banco: aparece e é obrigatório quando o tipo é
2046, e é gravado vazio nos outros tipos. Não temos o código da tela nova para confirmar.

**NJ-D2 — o que o Lookup mostra.** Natureza jurídica: `"{Classificação} - {Descrição}"` (por exemplo
"101-5 - Órgão Público do Poder Executivo Federal"), com busca pela classificação ou pela descrição, como no CNAE. Grau
de instrução: a Descrição.

**GI-D1 — onde fica o Grau de instrução.** A tabela é da Gestão RH (MOD-09), que ainda não tem projeto no sistema novo,
e a rotina 142 está no menu do Acesso Global. Proponho fazer o cadastro no Acesso Global agora e registrar a mudança
para o MOD-09 quando ele começar.

## 7. O que entra

- **Backend (Acesso Global):**
  - entidades `NaturezaJuridica` e `GrauInstrucao` (POCO) e mappings Fluent API, com `DbSet` nos dois contextos;
  - serviços com lista paginada, por id, lookup (NJ-D2), incluir, alterar e excluir, com id pelo sequencial
    (`NaturezaJuridica` e `GrauInstrucao`);
  - controllers `api/NaturezaJuridica` e `api/GrauInstrucao`.
- **Componente (genérico):** E7 `opcoesDoBanco` e E8 `tipo: 'inteiro'`, com testes de unidade. A spec do cadastro em
  grade ganha as duas na lista de extensões.
- **Front:** `pages/AcessoGlobal/FNaturezaJuridica` (rota `/acesso-global/naturezajuridica`, rotina 16) e
  `pages/AcessoGlobal/FGrauInstrucao` (rota `/acesso-global/igrauinstrucao`, rotina 142).
- **Lookup (Regra 20):** os tipos `naturezaJuridica` e `grauInstrucao` entram no catálogo. A Entidade passa a usá-los
  no RV-39.
- **RV novo:** conferir a Natureza jurídica com a tela `FNaturezaJuridica` e as regras do Tipo ente governamental
  quando a versão nova do legado aparecer. **RV novo (GI-D1):** mover o Grau de instrução para o MOD-09.

## 8. Parâmetros (Regra 21)

Conferido no legado: `NaturezaJuridica.cs` e `GrauInstrucao.cs` não leem nenhum `Parametros.X`. Nada entra na matriz
PAR.

## 9. Pronto quando

1. Os dois cadastros com lista, inclusão, alteração e exclusão, com id pelo sequencial.
2. Testes de unidade das regras da §5 e das extensões E7 e E8. Testes BancoReal com rollback para:
   - o mapeamento e os sequenciais;
   - a regravação de todas as naturezas jurídicas do banco pelo serviço, sem nenhuma recusada;
   - o CRUD e a exclusão em uso.
3. `dotnet build` sem erro nem aviso novo; `dotnet test`, `npm run build` e `npx vitest run` passando.
