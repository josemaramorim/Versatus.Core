# Spec — Cadastro dinâmico (componente) + País, Estado e Tipo de logradouro

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-28 (CD-D1 e CD-D2 como propostos)
> **Módulo:** MOD-02 (Acesso Global) · **Tarefa:** PX-20a (etapa 1 da Entidade totalmente funcional, decisão 2026-12-28)
> **Branch:** `feat/mod-02-cadastro-dinamico` · **Regras:** 18 (FK antes), 19 (enumerado), 20 (Lookup), 21 (parâmetro)

## 1. Por que

A Entidade (RV-38) precisa dos cadastros de Cidade, Bairro e Tipo de logradouro (PX-20). Pela Regra 18, a Cidade
precisa antes de País e Estado (FKs `GLOCIDADE.IDGLOPAIS` e `GLOCIDADE.UF`). A Cidade e o Bairro ficam para a tarefa
seguinte (PX-20b), com spec própria.

No legado existem dois tipos de rotina de cadastro (`GLOROTINA.IDTIPOROTINA`, enumerado `TipoRotina`):

| Tipo | Código | Como o legado abre |
| :--- | :--- | :--- |
| Cadastro | 79 | tela própria (`FCidade`, `FBairro`…) |
| Cadastro dinâmico | 136 | `MostraForm.CriarCadastroDinamico`: um `FBaseCadastro` montado a partir da classe (`DynamicFormBuilderCadastro`): o campo principal (`FormGrade(..., true)`) no nome, o check Ativo quando a classe tem `Ativo`, e os outros campos marcados com `FormGrade(ordem, título)`, na ordem |

| Rotina | Nome | Tipo | Objeto | Rota no sistema novo (`MenuService.FormatRota`) |
| :--- | :--- | :--- | :--- | :--- |
| 48 | País | Cadastro (79) | `FPais` | `/acesso-global/pais` |
| 15 | Estado | Cadastro (79) | `FEstado` | `/acesso-global/estado` |
| 19 | Tipo de logradouro | Cadastro dinâmico (136) | `ITipoLogradouro` | `/acesso-global/itipologradouro` |

**DÚVIDA CD-D1:** as telas `FPais` e `FEstado` **não estão no snapshot** `projeto_tag_1906` (só as classes do servidor
`Pais.cs` e `Estado.cs`, que têm as marcações `FormGrade`). Proposta: montar as duas com o mesmo componente do
cadastro dinâmico, a partir das marcações `FormGrade` das classes, sem inventar campo. Se a tela real tiver algo a mais,
entra quando ela aparecer (registro como RV).

## 2. Componente de cadastro dinâmico (front)

Um componente genérico, `components/crud/CadastroDinamico/`, que monta o cadastro inteiro a partir de uma descrição:

```ts
interface ICampoDinamico {
  campo: string;          // nome no DTO
  titulo: string;         // título do FormGrade do legado
  tipo: 'texto' | 'booleano';
  tamanho?: number;       // tamanho da coluna no banco
  obrigatorio?: boolean;  // coluna NOT NULL
  somenteInclusao?: boolean; // ex.: UF do Estado (não muda depois de gravado)
  maiusculas?: boolean;
}
interface IDescricaoCadastroDinamico {
  titulo: string; api: string; campoId: string;
  campoPrincipal: ICampoDinamico;   // FormGrade(0, ..., true)
  campos: ICampoDinamico[];         // na ordem do FormGrade
  temAtivo: boolean;                // a classe tem Ativo
}
```

- Usa o `CadastroBasePage` e o `BaseCadastroConfig` que já existem (lista paginada, Novo, Editar, Excluir, aviso de
  gravação do PR #102). Não muda o `CadastroBasePage`.
- **Lista:** Id, o campo principal, os outros campos na ordem do `FormGrade`, e Ativo. **Filtros:** texto (campo
  principal) e Ativo (Todos/Sim/Não), como nos outros cadastros.
- **Formulário:** campo principal e Ativo na primeira linha, como no `FBaseCadastro`; os outros campos abaixo, na
  ordem. Texto vira `TextField` com `maxLength` = tamanho do banco; booleano vira `Checkbox`.
- Regras de tela que dependem do cadastro (ex.: Estado desmarca "Exige registro sistema") entram por uma função
  opcional `aoAlterar(campo, valor, registro)` da descrição.
- Cada cadastro tem a sua pasta `pages/AcessoGlobal/F<Nome>/` com a descrição, o `schema.ts` (regras de §4 que a tela
  confere antes de enviar) e o `schema.test.ts`.
- **Extensões genéricas já feitas** (cada uma aprovada na spec do primeiro cadastro que a usou): E1 campo de FK com o
  `Lookup`, E2 campo só de leitura, E3 `aoAlterar` que pode consultar o servidor, E4 trava de registro
  (spec_cadastro_cidade_bairro); E5 campo enumerado com lista fixa de opções (`tipo: 'enumerado'`, `opcoes`) e E6 campo
  visível por condição (`visivel(registro)`; escondido, não é conferido) (spec_cadastro_tipo_especifico); E7 opções do
  enumerado vindas do banco (`opcoesDoBanco: idPai`, GET /api/TipoEnumerado/{idPai}, carregadas pela tela e pelo botão
  Info) e E8 campo inteiro (`tipo: 'inteiro'`: só dígitos, começa em 0, vai como número) (spec_cadastro_natureza_grau).
- **E9 — lista de enumerados** (`tipo: 'listaEnumerado'`, com `opcoesDoBanco`): marca vários valores da lista do banco; vai ao
  servidor como lista de códigos, só opções e sem repetir, e o servidor grava um por linha numa tabela filha, conferindo
  cada código (Regra 19) (spec_cadastros_cliente_grade — tipos de forma de pagamento do Conceito do cliente).
- **Regra 22:** todo formulário ou cadastro novo é conferido contra este componente antes da spec, mesmo com tela
  própria no legado; quando couber, a spec pede a aprovação do usuário para usá-lo.
- Os outros 21 cadastros dinâmicos do legado (Portador, Forma de cobrança, Grupo da condição — PX-17..19 —, Categoria,
  Grupo, Natureza jurídica, Tipo de contato do PX-21…) passam a usar o componente quando chegar a vez de cada um.

## 3. Backend (um serviço por cadastro, mesmo padrão do Histórico padrão)

- Endpoints em `api/<nome>`: `GET paginado` (materializa antes de paginar — SQL 2008), `GET {id}`, `POST`, `PUT {id}`,
  `DELETE {id}`, `GET lookup?texto=` (para o `Lookup`, Regra 20). Escrita por `Context`, leitura por `ReadContext`.
- Id pelo `IGeradorSequencial` com o nome do sequencial do legado (`GLOSEQUENCIAL.NOMEOBJETO`, conferido no banco):

| Cadastro | Chave | Sequencial | Número no dev = maior id |
| :--- | :--- | :--- | :--- |
| País | `IDGLOPAIS` | `Pais` | 3 = 3 |
| Estado | `UF` (o sequencial vai em `IDSEQUENCIALESTADO`) | `SequencialEstado` (`AutoSequencial("IdSequencialEstado")`) | 27 = 27 |
| Tipo de logradouro | `IDGLOTIPOLOGRADOURO` | `TipoLogradouro` | 499 = 499 |

- Auditoria como no legado (`OnBeforeExecutarPersistir`): na inclusão usuário/data/hora de inclusão; na alteração
  usuário/data/hora de alteração.
- `ALIQUOTAREDUCAOCOMPRAGOVERNO` (País e Estado) existe no banco mas não na classe do legado do snapshot: **não é
  mapeada** (fica o default 0 do banco). Registro como RV para conferir quando o fiscal (MOD-07) migrar.

### 3.1 Correção das entidades e mappings que já existem (fidelidade ao legado e ao banco)

As classes `Pais`, `Estado` e `TipoLogradouro` em `Domain/Location/` foram criadas antes, com nomes e tamanhos que não
batem com o legado nem com o banco:

| Classe | Hoje | Corrigido |
| :--- | :--- | :--- |
| `Pais` | `Abreviacao` 10 obrigatória, `Descricao` 100, `CodigoBACEN` obrigatório | `Abreviacao` 3 opcional, `Descricao` 50, `CodigoBACEN` 4 opcional no banco (a regra do §4 obriga na gravação) |
| `Estado` | chave `IdEstado` = `IDSEQUENCIALESTADO` (coluna **anulável**); `IdPais` e `Pais` **inventados** (a tabela não tem país); `Sigla`/`Nome`; `Descricao` 100 | chave `Uf` (PK real); `IdSequencialEstado` `int?`; sem `IdPais`; `Uf`/`Descricao` (nomes do legado); `Descricao` 30 |
| `TipoLogradouro` | `Nome`, `Abreviacao` 10, `Descricao` 100 | `Descricao`, `Abreviacao` 5, `Descricao` 30 |

A troca de nome (`Sigla`→`Uf`, `Nome`→`Descricao`) atinge `CidadeMapping` (principal key), `LocalizacaoService`,
`LocalizacaoRepository` e a tela da Entidade só onde lê `estado`; os campos da Cidade (`SiglaEstado`, `Nome`) ficam para
a PX-20b. Se o modelo do EF mudar, entra uma migration vazia de baseline (não mexe no banco), como no E4/E5.

## 4. Regras (Matriz RTV) — transcritas do legado, mensagens exatas

`Limpo(s)` = `Funcoes.ReplaceClearString(s, true, true, true)` do legado (tira acentos, `\n`, troca `\r`/tab por espaço,
retira os caracteres da lista de `ReplaceTexto`, `.`, `-`, `,` e o que não é ASCII), transcrita **sem corrigir** (a
expressão regular dela tem um erro de colchetes; reproduzo igual). `Numerico`/`Letra` = `ValidarStringNumerica` /
`ValidarStringLetra` (ignoram espaços; vazio = válido).

### País (`Pais.cs`)

| Id | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-PA-01 | Descrição obrigatória (NOT NULL; campo principal do `FBaseCadastro`) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |
| VAL-PA-02 | Código BACEN vazio | `Deve ser informado o código do BACEN.` | servidor | unidade |
| VAL-PA-03 | Código BACEN com tamanho ≠ 4 | `O código do BACEN deve conter 4 caracteres numéricos.` | servidor | unidade |
| VAL-PA-04 | Código BACEN não numérico | `O código do BACEN deve conter somente caracteres numéricos.` | servidor | unidade |

Campos (`FormGrade`): **Descrição** (principal, 50), Abreviação (3), Cód. Bacen (4), Ativo.
Obs.: no dev, Canadá e Japão estão sem BACEN; como no legado, alterar um deles pede o BACEN.

### Estado (`Estado.cs`)

| Id | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-ES-01 | "Exige registro sistema" marcado sem "Exige identificação responsável técnico" | `Para marcar 'Exige registro sistema', deve ser marcado a opção 'Exige identificação responsável técnico'.` | servidor | unidade |
| VAL-ES-02 | `Limpo(Descrição)` com menos de 2 caracteres | `Deve ser informado no mínimo 2 caracteres para descrição do estado.` | servidor | unidade |
| VAL-ES-03 | Inclusão: UF com caractere que não é letra | `A UF deve conter somente letras.` | servidor | unidade |
| VAL-ES-04 | Inclusão: UF (sem espaços nas pontas) com tamanho ≠ 2 | `A UF ({uf}) deve conter 2 caracteres.` | servidor | unidade |
| VAL-ES-05 | Inclusão: UF já cadastrada (`UF LIKE '{uf}'`) | `A UF ({uf}) informada já está cadastrada. Verifique.` | servidor | unidade + BancoReal |
| VAL-ES-06 | Alteração tentando mudar a UF | `NÃO é permitido alterar a UF.` (campo só na inclusão na tela) | servidor + tela | unidade + schema |
| VAL-ES-07 | Código IBGE informado com tamanho ≠ 2 | `O código do IBGE deve conter 2 caracteres numéricos.` | servidor | unidade |
| VAL-ES-08 | Código IBGE informado não numérico | `O código do IBGE deve conter somente caracteres numéricos.` | servidor | unidade |
| VAL-ES-09 | Código IBGE vazio (`GLOESTADO.CODIGOIBGE` é NOT NULL; o legado não valida antes e o banco recusa) | `O campo Cód. IBGE é obrigatório` | servidor | unidade |
| OP-ES-01 | UF gravada em maiúsculas | — | servidor + tela | unidade |
| OP-ES-02 | Desmarcar "Exige identificação responsável técnico" desmarca "Exige registro sistema" | — | servidor + tela (`aoAlterar`) | unidade + schema |
| OP-ES-03 | Inclusão com descrição "EXTERIOR" (qualquer caixa): descrição = `EXTERIOR`, UF = `EX`, IBGE = `99` (`SetInfoEstado`) | — | servidor + tela | unidade |

Campos (`FormGrade`): **Descrição** (principal, 30), UF (2, só na inclusão, maiúsculas), Cód. IBGE (2), Exige
identificação responsável técnico, Exige registro sistema, Ativo.

### Tipo de logradouro (`TipoLogradouro.cs`)

| Id | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-TL-01 | Descrição obrigatória (NOT NULL; campo principal) | mensagem padrão de obrigatório | servidor + `required` | unidade + schema |

Campos (`FormGrade`): **Descrição** (principal, 30), Abreviação (5), Ativo. A classe não tem outra regra.

### Comum aos três

| Id | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-CD-01 | Texto maior que a coluna do banco | mensagem padrão de tamanho | servidor + `maxLength` | unidade |
| OP-CD-01 | Exclusão de registro em uso (ver CD-D2) | `Este registro está sendo usado e não pode ser excluído.` | servidor | unidade |

**DÚVIDA CD-D2 — exclusão de registro em uso:** no legado quem recusa é a FK do banco (erro de banco). País, Estado e
Tipo de logradouro são usados por dezenas de tabelas (Cidade, endereços, venda, MDF-e, tributos…). Proposta, no
caminho do HP-D1: o serviço tenta excluir dentro da transação e, se o SQL Server recusar por FK (erro 547), desfaz e
devolve a mensagem acima, sem erro 500. Alternativa: conferir tabela por tabela antes (lista longa e que muda a cada
módulo).

## 5. Lookup (Regra 20)

Entram no catálogo `components/common/Lookup/catalogo.ts` os tipos `pais` e `tipoLogradouro`, com busca pela listagem
paginada e botão Info abrindo o cadastro. O `estado` fica para a PX-20b (Cidade, a primeira tela com FK de Estado): a
chave dele é a UF (texto) e o `Lookup` hoje só aceita id numérico; a extensão genérica para chave texto entra lá (RV-49). As telas que já usam esses campos passam a usar o `Lookup` quando forem
feitas (a Cidade na PX-20b, o endereço da Entidade no RV-38).

## 6. Parâmetros (Regra 21)

Conferido no legado: `Pais.cs`, `Estado.cs` e `TipoLogradouro.cs` **não leem nenhum `Parametros.X`**. Nada entra na
matriz PAR.

## 7. Pronto quando

1. Componente de cadastro dinâmico com teste (lista, formulário montado pela descrição, `aoAlterar`).
2. País, Estado e Tipo de logradouro: lista, inclusão, alteração e exclusão funcionando, id pelo sequencial,
   auditoria, cada regra do §4 com teste (servidor) e schema com `schema.test.ts`.
3. Teste BancoReal só leitura: chaves, tamanhos, sequenciais e a consulta de UF repetida contra o banco de dev.
4. Rotas `/acesso-global/pais`, `/acesso-global/estado` e `/acesso-global/itipologradouro` abrindo pelo menu.
5. `dotnet build` 0 erro, `dotnet test` e `npm run build`/`npx vitest run` verdes.
