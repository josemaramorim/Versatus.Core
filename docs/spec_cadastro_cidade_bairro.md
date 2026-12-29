# Spec — Cadastro de Cidade e Bairro (PX-20b)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-28 (Regra 22: cadastro em grade com E1..E4; CB-D1..D4 como propostos)
> **Módulo:** MOD-02 (Acesso Global) · **Branch:** `feat/mod-02-cidade-bairro`
> **Plano:** "Entidade totalmente funcional" (decisão do usuário 2026-12-28), etapa 1 — depois da PX-20a (País, Estado,
> Tipo de logradouro, PR #105).
> **Legado:** `FCidade.cs` (76 l) + `FCidade.Designer.cs`, `FBairro.cs` (84 l) + `FBairro.Designer.cs` (cliente);
> `Cidade.cs` (699 l), `Bairro.cs` (452 l), `Consulta/BairroConsulta.cs` (servidor).
> **Banco de dev:** `GLOCIDADE` 11.623 linhas (11.307 do sistema), `GLOBAIRRO` 64.151 (56.041 do sistema).

## 1. Origem

| Rotina | Cadastro | Tipo | Objeto | Rota nova |
| :--- | :--- | :--- | :--- | :--- |
| 12 | Cidade | 79 (Cadastro) | `FCidade` | `/acesso-global/cidade` |
| 8 | Bairro | 79 (Cadastro) | `FBairro` | `/acesso-global/bairro` |

As duas telas herdam `FBaseCadastro` (Novo, Alterar, Excluir, Localizar) e não têm abas nem grades internas.

## 2. Regra 22 — cabe no cadastro em grade?

Conferência item por item do que as telas do legado fazem:

| # | Tela | O que o legado faz | No cadastro em grade |
| :--- | :--- | :--- | :--- |
| 1 | as duas | Descrição (campo principal) e Ativo na primeira linha | já existe |
| 2 | Cidade | CEP (texto, máscara de CEP, 8 dígitos), Cód. IBGE (texto, 7) | já existe (campo texto) |
| 3 | Cidade | País (`LookupEdit` de `IPais`) e UF (`LookupEdit` de `IEstado`) | **extensão E1**: campo de FK com o `Lookup` (Regra 20) |
| 4 | Bairro | Cidade (`LookupEdit` de `ICidade`) | **extensão E1** |
| 5 | Cidade | UF é chave texto (`GLOESTADO.UF`) | **extensão do `Lookup`** para chave texto (RV-49) |
| 6 | Bairro | UF só para ver, vinda da cidade (`BinderEnableChanging`: `Uf` sempre travado) | **extensão E2**: campo só de leitura |
| 7 | Cidade | Trocar o país preenche ou limpa CEP, Cód. IBGE e UF (`AtualizacaoDinamica` + `SetInfoPais`, consulta o servidor) | **extensão E3**: `aoAlterar` que pode consultar o servidor |
| 8 | Bairro | Trocar a cidade atualiza a UF (`AfterBizObjectUpdate` de `IdCidade`) | **extensão E3** |
| 9 | as duas | Registro do sistema (`SISTEMA = 1`) com usuário que não é o master: tudo travado e Excluir desligado (`PermiteAlterarCidade` / `PermiteAlterarBairro`) | **extensão E4**: trava de registro do sistema |
| 10 | Bairro | Localizar pela `vwlBairro` (bairro, cidade e UF) | lista do servidor com cidade e UF (sem extensão) |

**As quatro extensões são genéricas** e servem a mais de um cadastro: E1 (FK) vale para Cidade, Bairro e muitos dos
21 cadastros em grade que ainda vêm (Portador, Forma de cobrança…); E2 e E3 valem para Cidade e Bairro; E4 vale para
todo cadastro com coluna `SISTEMA`. **Extensões só de um cadastro: nenhuma.** Pelo limite da Regra 22, os dois cabem no
cadastro em grade.

➡️ **Peço a sua aprovação para fazer Cidade e Bairro com o cadastro em grade**, com as extensões E1..E4 e a do `Lookup`.

## 3. Backend

### 3.1 Correção das entidades e mappings que já existem

| Classe | Hoje | Corrigido (legado + `INFORMATION_SCHEMA`) |
| :--- | :--- | :--- |
| `Cidade` | `SiglaEstado`, `Nome` 100, `CEP`, `CodigoCidade` `int`; faltam `Chave`, `CodigoCidadeSubdistrito`, `Sistema`, `IdTipoCidade` | `Uf` 2, `Descricao` 50, `Cep` 8, `CodigoIBGE` 7, `Chave` 10, `CodigoCidade` e `CodigoCidadeSubdistrito` `int?`, `Sistema`, `Latitude`/`Longitude` `decimal?`, `IdTipoCidade` `int`, auditoria |
| `Bairro` | `Nome` 100; faltam `Chave` e `Sistema` | `Descricao` 100, `Chave` 10, `Sistema`, auditoria |

A troca de nome (`SiglaEstado`→`Uf`, `Nome`→`Descricao`, `CEP`→`Cep`) atinge `EntidadeEndereco`, `Endereco`,
`EnderecoService`, `EntidadeService` e a `Localizacao` — só os nomes, sem mudar regra.

**Tipo da cidade (Regra 19):** `IDTIPOCIDADE` é FK de `GLOTIPOENUMERADO` pai 1794; os códigos do banco (1795 Cidade,
1796 Distrito, 1797 Povoado) batem com o enum `TipoCidade` do legado (o legado chama o 1797 de `Localidade`). A tela não
mostra o tipo; na inclusão grava 1795, como o construtor do legado.

**Inclusão** (construtor do legado e o que o banco tem nas cidades criadas pelo usuário): Ativo marcado, tipo 1795,
`Sistema` desmarcado, latitude e longitude 0, `CodigoCidade`, `CodigoCidadeSubdistrito` e `Chave` vazios (NULL).

**Sequenciais** (`GLOSEQUENCIAL.NOMEOBJETO`, conferido no banco): `Cidade` = 11.855 = maior id; `Bairro` = 67.574 =
maior id.

### 3.2 Endpoints

`api/Cidade` e `api/Bairro`, iguais aos da PX-20a: `GET paginado` (com filtro de texto, Ativo, e UF na cidade / cidade no
bairro), `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `GET lookup?texto=`. Mais um, para o item 7:
`GET api/Cidade/info-pais/{idPais}` devolve o CEP, o Cód. IBGE e a UF que o legado preenche ao trocar o país.

A listagem materializa antes de paginar (SQL 2008), com só as colunas da lista. O bairro tem 64 mil linhas: o filtro
por cidade reduz a consulta.

## 4. Regras (Matriz RTV) — transcritas do legado, mensagens exatas

### Cidade (`Cidade.Validate` = `base.Validate` + `ValidarCidade` + `ValidarCodigoIBGE`; o primeiro erro interrompe)

| ID | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-CI-01 | Descrição, UF e País obrigatórios (NOT NULL) | `O campo {Descrição/UF/País} é obrigatório` | servidor + tela | unidade + schema |
| VAL-CI-02 | Tamanhos do banco (Descrição 50, UF 2, CEP 8, Cód. IBGE 7) | mensagem padrão de tamanho | servidor + tela | unidade + schema |
| VAL-CI-03 | `Limpo(Descrição)` com menos de 2 caracteres | `Deve ser informado no mínimo 2 caracteres para descrição da cidade.` | servidor | unidade |
| VAL-CI-04 | CEP informado não numérico | `Para o CEP deve ser informado somente caracteres numéricos.` | servidor | unidade |
| VAL-CI-05 | CEP informado com tamanho ≠ 8 | `Para o CEP deve ser informado 8 caracteres.` | servidor | unidade |
| VAL-CI-06 | Já existe cidade com a mesma descrição, país e UF (outra, na alteração) | `Para a cidade '{descrição}' informada já EXISTE um cadastro com ID: {id}.` | servidor | unidade + BancoReal |
| VAL-CI-07 | Cód. IBGE informado (sem espaços nas pontas) não numérico | `O código do IBGE deve conter somente caracteres numéricos.` | servidor | unidade |
| VAL-CI-08 | Cód. IBGE informado com tamanho ≠ 7 | `O código do IBGE deve conter 7 caracteres numéricos.` | servidor | unidade |
| VAL-CI-09 | Os 2 primeiros dígitos do Cód. IBGE diferentes do Cód. IBGE do estado | `O código do IBGE informado na cidade é inválido em relação ao do estado.\r\nNo campo IBGE está '{2 dígitos}' e no cadastro do Estado '{IBGE do estado}'.` | servidor | unidade |
| OP-CI-01 | Descrição gravada sem espaços nas pontas (setter) | — | servidor | unidade |
| OP-CI-02 | Cód. IBGE gravado sem espaços nas pontas (`ValidarCodigoIBGE`) | — | servidor | unidade |
| OP-CI-03 | Trocar o país (`SetInfoPais`): país diferente do país da filial logada → CEP `00000000`, Cód. IBGE `9999999` e UF = a do estado `EX` (vazia se não existir); mesmo país da filial, país vazio ou filial sem país → CEP, Cód. IBGE e UF **limpos** (ver CB-D3) | — | servidor (`info-pais`) + tela | unidade |
| OP-CI-04 | Registro do sistema (`PermiteAlterarCidade`): só o usuário master (1) altera ou exclui uma cidade com `SISTEMA = 1` | ver CB-D1 | servidor + tela | unidade |
| OP-CI-05 | Auditoria: na inclusão usuário/data/hora de inclusão; na alteração, de alteração | — | servidor | unidade |

**País da filial logada** (`GetEntidadePaisFilialLogado`): o primeiro endereço ativo do tipo Comercial (10) da entidade
da filial (`GLOFILIAL.IDGLOFILIAL` = `IDGLOENTIDADE`), e o país da cidade dele. No dev: filial 1 → Brasil (1).

**Comparação do banco:** a descrição repetida (VAL-CI-06) usa a comparação do SQL Server (`Latin1_General_CI_AI`, sem
diferenciar maiúsculas nem acentos), como o legado. O banco de dev já tem 377 pares descrição+UF repetidos (quase todos
do sistema, distritos e povoados); a regra só vale ao gravar o próprio registro.

### Bairro (`Bairro.Validate` = `base.Validate` + `ValidarBairro`)

| ID | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| VAL-BA-01 | Descrição e Cidade obrigatórias (NOT NULL) | `O campo {Descrição/Cidade} é obrigatório` | servidor + tela | unidade + schema |
| VAL-BA-02 | Descrição até 100 caracteres | mensagem padrão de tamanho | servidor + tela | unidade + schema |
| VAL-BA-03 | `Limpo(Descrição)` com menos de 2 caracteres | `Deve ser informado no mínimo 2 caracteres para descrição do bairro.` | servidor | unidade |
| VAL-BA-04 | Já existe bairro com a mesma descrição na mesma cidade (outro, na alteração) | `O bairro/cidade ({bairro}/{cidade}) informado já foi cadastrado. Verifique.` | servidor | unidade + BancoReal |
| OP-BA-01 | Descrição gravada sem espaços nas pontas | — | servidor | unidade |
| OP-BA-02 | UF só para ver, da cidade escolhida | — | tela | schema |
| OP-BA-03 | Registro do sistema (`PermiteAlterarBairro`): igual à OP-CI-04 | ver CB-D1 | servidor + tela | unidade |
| OP-BA-04 | Auditoria, igual à OP-CI-05 | — | servidor | unidade |

### As duas

| ID | Regra | Mensagem | Onde | Teste |
| :--- | :--- | :--- | :--- | :--- |
| OP-CD-01 | Exclusão de registro em uso (FK do banco, erro 547; a cidade é usada por 18 tabelas e o bairro por 5) | `Este registro está sendo usado e não pode ser excluído.` | servidor | unidade + BancoReal |

## 5. Lookup (Regra 20)

- **Extensão do `Lookup` para chave texto** (RV-49): o valor passa a poder ser número ou texto; a busca por código exato
  continua só para número. Entra `estado` no catálogo.
- Entram `cidade` e `bairro`, com botão Info abrindo o cadastro.
- A descrição da cidade no `Lookup` mostra a UF (ver CB-D2): o banco de dev tem 1.025 nomes de cidade repetidos em UFs
  diferentes.
- O endereço da Entidade passa a usar esses `Lookup` no RV-38 (não nesta tarefa).

## 6. Parâmetros (Regra 21)

`Cidade.cs`, `Bairro.cs`, `FCidade.cs` e `FBairro.cs` não leem nenhum `Parametros.X` (conferido). Nada entra no
manifesto.

## 7. Decisões para aprovação

- **CB-D1 — mensagem da trava de registro do sistema.** No legado a tela só trava os campos e desliga o Excluir, sem
  mensagem. Na API vira recusa no servidor (alterar e excluir). Proponho:
  `Este registro é do sistema e só pode ser alterado pelo usuário master.`
- **CB-D2 — descrição da cidade no `Lookup`:** `{Descrição} - {UF}` (ex.: `Bom Jesus - PI`), porque há muitos nomes
  repetidos. A lista da tela já tem a coluna UF.
- **CB-D3 — trocar o país para o país da filial limpa CEP, Cód. IBGE e UF.** No `SetInfoPais` do legado o `finally`
  grava os três valores sempre, e eles só são preenchidos no caso de país estrangeiro; nos outros casos ficam vazios.
  Proponho reproduzir o legado como está: escolher o Brasil numa cidade brasileira limpa a UF, e o usuário escolhe de
  novo.
- **CB-D4 — `FCadastroBairroCidade`** (cadastro rápido de bairro e cidade a partir do endereço, 353 l) fica para o RV-38,
  junto com o endereço da Entidade.

## 8. Testes

- Unidade (SQLite em memória): cada VAL/OP acima, a trava do sistema por usuário, o `info-pais` nos três casos.
- BancoReal (rollback): tamanhos e nulidade contra `INFORMATION_SCHEMA`, chave, sequencial ≥ maior id, descrição
  repetida com a comparação do banco, exclusão em uso.
- Front (`schema.test.ts`): obrigatórios e tamanhos, UF só leitura no bairro, trava do sistema, `Lookup` com chave texto.
