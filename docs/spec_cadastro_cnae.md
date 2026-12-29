# Spec — CNAE no cadastro em grade (PX-22)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-29 (Regra 22 e CN-D1 como propostos)
> **Módulo:** MOD-02 (Acesso Global) · **Pendência:** PX-22 (`specs/modulos/MOD-05/tasks.md`) · **Branch:** `feat/mod-02-cnae`
> **Base:** `docs/spec_cadastro_dinamico.md` v1.0 (componente e padrão do backend da PX-20a)

## 1. Por que

O CNAE da entidade jurídica (`GLOENTIDADEJURIDICACNAE.IDGLOCNAE` e `GLOENTIDADEJURIDICA.IDGLOCNAEPRINCIPAL`) é FK
para `GLOCNAE`. Pela Regra 18, o cadastro do CNAE vem antes de os CNAEs da Entidade ficarem editáveis (RV-38).

## 2. Legado

- **Classe:** `acesso.global/Cnae.cs` (320 linhas). Propriedades: Descrição, Classificação, Classificação anterior e
  Ativo. Regras:
  - `Validate` (linhas 61-78): `base.Validate()`, depois as duas regras da classificação;
  - `OnBeforeExecutarPersistir` (linhas 82-98): a auditoria;
  - o construtor marca Ativo (linha 34).
- **Tela:** `FCnae` (`FBaseCadastro`, 28 + 167 linhas): só Descrição (o campo padrão do `FBaseCadastro`), Classificação
  e Ativo. A busca é `ICnaeConsulta` (`vwlCnae`: Id, Descrição, Classificação, Ativo). Título "CNAE". É a rotina **14**
  (`GLOROTINA`, tipo 79, objeto `FCnae`).
- **Classificação anterior:** não aparece na tela. Só a ferramenta `UpdateCodigoCnae` (Servidor.Tools, troca de versão
  da tabela CNAE) grava esse campo.
- **Sequencial:** `Cnae` (`GLOSEQUENCIAL` 17).

## 3. Conferência da Regra 22 — cabe no cadastro em grade

O legado tem tela própria, mas ela só tem campos simples:

| Item da tela `FCnae` | No cadastro em grade |
| :--- | :--- |
| Descrição (campo padrão do `FBaseCadastro`) | `campoPrincipal`, texto 200, obrigatório |
| Ativo | `temAtivo` |
| Classificação (texto, sem máscara) | campo texto 9, obrigatório |
| Lista (`vwlCnae`: Id, Descrição, Classificação, Ativo) | colunas da lista, nessa ordem |
| Novo, Alterar, Excluir | as do componente |
| Regra de tela própria | nenhuma |

Não precisa de nenhuma extensão. **Peço a sua aprovação para fazer o CNAE no cadastro em grade.**

## 4. Banco (`GLOCNAE`, conferido em `INFORMATION_SCHEMA`)

| Coluna | Tipo | Nulo |
| :--- | :--- | :--- |
| IDGLOCNAE | int (PK) | não |
| DESCRICAO | varchar(200) | não |
| CLASSIFICACAO | varchar(9) | não |
| ATIVO | smallint | não |
| CLASSIFICACAOANTERIOR | varchar(7) | sim |
| IDGLOUSUARIOINCLUSAO, DATAINCLUSAO, HORAINCLUSAO | int, datetime, datetime | sim |
| IDGLOUSUARIOALTERACAO, DATAALTERACAO, HORAALTERACAO | int, datetime, datetime | sim |

No banco de dev:
- **Registros:** 1.398 CNAEs, 1.397 ativos. Todas as classificações têm 7 dígitos. 1.397 registros têm
  Classificação anterior preenchida.
- **Repetidos:** 83 classificações aparecem mais de uma vez. O legado não confere repetição, e esta spec não acrescenta
  essa regra.
- **Sequencial:** `Cnae` = 1.398 = maior id.
- **Uso:** 5 tabelas apontam para `GLOCNAE`: `GLOENTIDADEJURIDICACNAE`, `GLOENTIDADEJURIDICA` (CNAE principal),
  `NFSDOCUMENTOSERVICO`, `NFSTIPODOCUMENTOFILIAL` e `NFSCNAESERVICOFISCALDETALHE`.

## 5. Regras (Matriz RTV) — mensagens exatas do legado

| Id | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-CN-01 | Descrição obrigatória (NOT NULL) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-CN-02 | Classificação obrigatória (NOT NULL) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-CD-01 | Texto maior que a coluna (Descrição 200, Classificação 9) | mensagem padrão de tamanho | servidor + `maxLength` | unidade |
| VAL-CN-03 | Classificação com menos de 7 caracteres (`Cnae.cs:66`) | `A classificação do CNAE, deve conter 7 (sete) caracteres numéricos.` | servidor | unidade |
| VAL-CN-04 | Classificação com caractere que não é número (`Cnae.cs:72`) | `A classificação do CNAE, deve conter SOMENTE caracteres numéricos.` | servidor | unidade |
| OP-CN-01 | Auditoria: usuário, data e hora de inclusão e de alteração | — | servidor | unidade |
| OP-CN-02 | Novo registro já marcado como Ativo (construtor) | — | tela | schema |
| OP-CN-03 | Alterar não mexe na Classificação anterior: ela não está na tela; na inclusão fica vazia | — | servidor | unidade |
| OP-CD-01 | Exclusão de registro em uso (FK do banco, erro 547) | `Este registro está sendo usado e não pode ser excluído.` | servidor | BancoReal com rollback |

Como no legado, VAL-CN-03 e VAL-CN-04 são conferidas nessa ordem, depois do obrigatório e do tamanho. Assim, uma
classificação com 8 ou 9 dígitos passa: o legado só recusa menos de 7, e a coluna aceita até 9.

## 6. Decisão para o usuário

**CN-D1 — o que o Lookup mostra.** No legado, a busca do CNAE mostra Descrição e Classificação em colunas. No
`Lookup`, que mostra uma linha só, proponho `"{Classificação} - {Descrição}"` (por exemplo
"0111301 - Cultivo de arroz"), com busca pela classificação ou pela descrição. Como há classificações repetidas, o
código sozinho não basta para identificar o CNAE.

## 7. O que entra

- **Backend:**
  - entidade `Cnae` (POCO) e mapping Fluent API;
  - `DbSet` nos dois contextos;
  - `CnaeService`: lista paginada (busca pela descrição ou pela classificação), por id, lookup (CN-D1), incluir,
    alterar, excluir, com id pelo sequencial `Cnae`;
  - controller `api/Cnae`.
- **Front:** `pages/AcessoGlobal/FCnae` (descrição + tela), na rota `/acesso-global/cnae` (`MenuService.FormatRota` da
  rotina 14).
- **Lookup (Regra 20):** o tipo `cnae` entra no catálogo, com botão Info. Os CNAEs da Entidade passam a usá-lo no
  RV-38.

## 8. Parâmetros (Regra 21)

Conferido no legado: `Cnae.cs`, `FCnae.cs` e `CnaeConsulta.cs` não leem nenhum `Parametros.X`. Nada entra na matriz
PAR.

## 9. Pronto quando

1. Lista, inclusão, alteração e exclusão funcionando, com id pelo sequencial.
2. Testes de unidade das regras da §5. Testes BancoReal com rollback para o mapeamento, o sequencial, a regravação de
   todos os CNAEs do banco pelo serviço (nenhum pode ser recusado) e a exclusão em uso.
3. `dotnet build` sem erro nem aviso novo; `dotnet test`, `npm run build` e `npx vitest run` passando.
