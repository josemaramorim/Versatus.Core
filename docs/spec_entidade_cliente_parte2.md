# Spec — Papel Cliente da Entidade, parte 2: grades (Cartões, Referência, Bem, Parente, Sócio)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-31 (CL2-D1..CL2-D5 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** papel Cliente, parte 2 (etapa 2 da Entidade) · **Data:** 2026-12-31
> **Legado:** `ClienteCartao.cs` (186 l), `ClienteReferencia.cs` (265 l), `ClienteBem.cs` (255 l),
> `ClienteParente.cs` (289 l), `ClienteSocio.cs` (310 l) e as listas `Cliente*Lista.cs`; `Cliente.cs` (l. 120–165 e
> 888–951, as listas); `FEntidade.cs` (grades `gridFormEditorCli*`, l. 2841–2855 e 3170–3265; `VerificarCpfSocio`
> l. 17008–17029; abas Pessoal e Sócio por tipo de pessoa, l. 18770–18772); `GlobalUtil.ValidarDataInformadaDataAtual`;
> `AcessoGlobalFactory.ValidacaoCpfCnpj`; enumerados em `geral/tipoenumerado.cs`

## 1. Objetivo

Hoje a aba Cliente mostra "em migração" nas sub-abas Referência, Bem e imóvel e Pessoal, e na grade de cartões da
sub-aba Financeiro. Esta parte torna editáveis as cinco listas do cliente, gravadas junto com a Entidade, numa
transação só:

| Lista | Tabela | Sub-aba no legado |
| :--- | :--- | :--- |
| Cartões | `GLOCLIENTECARTAO` | "2 Financeiro", grupo "Cartão" |
| Referências | `GLOCLIENTEREFERENCIA` | "3 Referência" |
| Bens | `GLOCLIENTEBEM` | "4 Bem e imóvel" |
| Parentes | `GLOCLIENTEPARENTE` | "5 Pessoal" (só pessoa **física**) |
| Sócios | `GLOCLIENTESOCIO` | "5 Sócio" (só pessoa **jurídica**) |

O SPC (`GLOCLIENTESPC`) **não** entra aqui: ver CL2-D1.

**Regra 18:** a única FK de cadastro é o Tipo de bem (`GLOTIPOBEM`, feito no cadastro em grade, PR #119). As outras FKs
são enumerados.
**Regra 19:** os cinco enumerados do legado têm os mesmos códigos que o banco, então ficam `enum`, e o servidor confere
o código ao gravar:

| Enum do legado | Grupo no `GLOTIPOENUMERADO` | Códigos |
| :--- | :--- | :--- |
| `TipoCartao` | 562 Tipo cartão | 563 Débito, 564 Crédito |
| `TipoReferencia` | 552 Tipo referência cliente | 553 Comercial, 554 Bancária, 555 Pessoal, 556 Outros |
| `SituacaoClienteBem` | 547 Situação do bem | 548 Quitado, 549 Alienado, 550 Hipotecado, 551 Outros |
| `TipoParente` | 557 Tipo parentesco | 558 Dependente, 559 Cônjuge, 560 Filiação, 561 Outros |
| `GrauParente` | 572 Grau parentesco | 573 Filho(a), 574 Pai, 575 Mãe, 576 Esposo(a), 577 Outros |

**Regra 20:** o tipo de bem usa `Lookup tipo="tipoBem"`. Os enumerados são listas do banco (`useEnumOptions`) num
`Select`, como nas outras abas.
**Regra 21:** nenhuma das cinco classes lê parâmetro diretamente. O CPF do sócio usa `AceitaCnpjCpfInvalido` (PAR-03, já
`coberto`) por `ValidacaoCpfCnpj`, como o CPF do contato. As cinco classes e as listas entram no manifesto; o total e o
teto de lacunas não mudam.
**Regra 22:** não se aplica. São listas dentro do cliente, não cadastros próprios.

## 2. Banco (banco de dev)

| Tabela | Coluna | Tipo | Nulo | Observação |
| :--- | :--- | :--- | :--- | :--- |
| `GLOCLIENTECARTAO` | `IDGLOCLIENTECARTAO` | int | não | PK, sequencial `ClienteCartao` |
| | `IDGLOCLIENTE` | int | não | FK `GLOCLIENTE` |
| | `IDTIPOCARTAO` | int | não | FK `GLOTIPOENUMERADO` (563, 564) |
| | `NOME` | varchar(30) | não | |
| `GLOCLIENTEREFERENCIA` | `IDGLOCLIENTEREFERENCIA` | int | não | PK, sequencial `ClienteReferencia` |
| | `IDGLOCLIENTE` | int | não | FK `GLOCLIENTE` |
| | `IDTIPOREFERENCIA` | int | não | FK `GLOTIPOENUMERADO` (553..556) |
| | `NOME` | varchar(50) | não | |
| | `TELEFONE` | varchar(30) | sim | |
| | `DATACADASTRO` | datetime | sim | |
| | `OBSERVACAO` | text | sim | |
| `GLOCLIENTEBEM` | `IDGLOCLIENTEBEM` | int | não | PK, sequencial `ClienteBem` |
| | `IDGLOCLIENTE` | int | não | FK `GLOCLIENTE` |
| | `IDGLOTIPOBEM` | int | não | FK `GLOTIPOBEM` |
| | `DESCRICAO` | varchar(50) | não | |
| | `VALOR` | numeric(23,8) | não | |
| | `IDSITUACAOBEM` | int | não | FK `GLOTIPOENUMERADO` (548..551) |
| | `OBSERVACAO` | text | sim | |
| `GLOCLIENTEPARENTE` | `IDGLOCLIENTEPARENTE` | int | não | PK, sequencial `ClienteParente` |
| | `IDGLOCLIENTE` | int | não | FK `GLOCLIENTE` |
| | `IDTIPOPARENTESCO` | int | não | FK `GLOTIPOENUMERADO` (558..561) |
| | `IDGRAUPARENTESCO` | int | não | FK `GLOTIPOENUMERADO` (573..577) |
| | `NOME` | varchar(50) | não | |
| | `DATANASCIMENTO` | datetime | sim | |
| | `TELEFONE` | varchar(30) | sim | |
| | `RENDA` | numeric(23,8) | sim | |
| | `OBSERVACAO` | text | sim | |
| `GLOCLIENTESOCIO` | `IDGLOCLIENTESOCIO` | int | não | PK, sequencial `ClienteSocio` |
| | `IDGLOCLIENTE` | int | não | FK `GLOCLIENTE` |
| | `NOME` | varchar(50) | não | |
| | `CPF` | varchar(11) | sim | |
| | `RG` | varchar(30) | sim | |
| | `DATANASCIMENTO` | datetime | sim | |
| | `ASSINA` | smallint | não | bool |
| | `PARTICIPACAO` | numeric(8,4) | sim | |
| | `ATIVO` | smallint | não | bool |

Sem triggers. Nenhuma outra tabela aponta para as cinco. **As cinco tabelas estão vazias no dev**, e nenhuma das cinco
tem linha em `GLOSEQUENCIAL`. O gerador cria a linha no primeiro uso, com MAX + 1, como o `GetSequencialPai` do legado
(o mesmo que já acontece com os outros sequenciais).

## 3. Regras do legado

### 3.1 Cartão (`ClienteCartao`)

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-CC-01 | Mesmo tipo com o mesmo nome (sem diferenciar maiúsculas) em outro cartão da lista (ativa: chamada nos setters de Nome e Tipo) | "Este tipo de cartão com o nome já foram informados." | diálogo e servidor |
| VAL-CC-02 | Tipo e nome obrigatórios: colunas NOT NULL, sem mensagem no legado (CL2-D3) | novas: "Deve ser informado o tipo do cartão." / "Deve ser informado o nome do cartão." | diálogo e servidor |

**Grade:** Tipo · Nome.

### 3.2 Referência (`ClienteReferencia`)

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-CR-01 | Data de cadastro posterior à data atual. Referência nova vem com a data atual | "A data cadastro da referência deve ser MENOR ou IGUAL a data atual '{dd/MM/yyyy}'." | diálogo e servidor |
| VAL-CR-02 | Tipo e nome obrigatórios (CL2-D3) | novas: "Deve ser informado o tipo da referência." / "Deve ser informado o nome da referência." | diálogo e servidor |
| OP-CR-01 | Telefone só dígitos, até 30 (`Mascara("#…#")` com 30 posições) | — | diálogo |

A regra de referência repetida (`ValidarReferenciaUnico`) está **desligada** no legado: as duas chamadas estão
comentadas. Fica de fora (CL2-D4).

**Grade:** Tipo · Nome · Telefone · Data cadastro · Observação.

### 3.3 Bem (`ClienteBem`)

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-CB-01 | Valor negativo | "Valor inválido.\r\nValor fora da faixa permitida." (`ValorForaFaixa`) | diálogo e servidor |
| VAL-CB-02 | Tipo de bem, descrição e situação obrigatórios (CL2-D3). Valor vazio grava 0 (coluna NOT NULL, `double` no legado) | novas: "Deve ser informado o tipo do bem." / "Deve ser informada a descrição do bem." / "Deve ser informada a situação do bem." | diálogo e servidor |
| VAL-CB-03 | Tipo de bem inexistente | nova: "Tipo de bem não encontrado." | servidor |

A regra de bem repetido (`ValidarBemUnico`) está **desligada** no legado (chamadas comentadas). Fica de fora (CL2-D4).

**Grade:** Tipo (código) · Descrição tipo (`TipoBem.Descricao`) · Descrição · Situação · Valor · Observação.

### 3.4 Parente (`ClienteParente`) — só pessoa física

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-CP-01 | Data de nascimento igual ou posterior à data atual | "A data nascimento '{dd/MM/yyyy}' informada deve ser INFERIOR a data atual ({dd/MM/yyyy})." | diálogo e servidor |
| VAL-CP-02 | Tipo, grau e nome obrigatórios (CL2-D3) | novas: "Deve ser informado o tipo do parente." / "Deve ser informado o grau do parente." / "Deve ser informado o nome do parente." | diálogo e servidor |
| OP-CP-01 | Telefone só dígitos, até 30 | — | diálogo |

A regra de parente repetido (`ValidarParenteUnico`) está **desligada** no legado. Fica de fora (CL2-D4). O legado não
recusa renda negativa; o sistema novo também não.

**Grade:** Tipo · Grau · Nome · Data nascimento · Telefone · Renda · Observação.

### 3.5 Sócio (`ClienteSocio`) — só pessoa jurídica

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-CS-01 | Nome repetido (sem diferenciar maiúsculas) em outro sócio da lista | "Este nome já foi informado." | diálogo e servidor |
| VAL-CS-02 | CPF repetido em outro sócio da lista; se o nome também repete | "Este CPF já foi informado" / "Este nome com o CPF já foram informados." | diálogo e servidor |
| VAL-CS-03 | CPF inválido com `AceitaCnpjCpfInvalido` desligado: recusa | "CNPJ ou CPF inválido." | diálogo e servidor |
| VAL-CS-04 | CPF inválido com `AceitaCnpjCpfInvalido` ligado: a tela pergunta. "Não" limpa o CPF, "Sim" mantém (`VerificarCpfSocio`) | "CPF/CNPJ é inválido. Deseja aceitar assim mesmo ? " | diálogo |
| VAL-CS-05 | Participação fora de 0 a 100 | "Valor inválido.\r\nValor fora da faixa permitida." | diálogo e servidor |
| VAL-CS-06 | Data de nascimento igual ou posterior à data atual | a mesma de VAL-CP-01 | diálogo e servidor |
| VAL-CS-07 | Nome obrigatório (CL2-D3) | nova: "Deve ser informado o nome do sócio." | diálogo e servidor |
| OP-CS-01 | Sócio novo: Ativo ligado, Assina desligado. CPF só dígitos, até 11 (máscara CPF) | — | diálogo |

**Grade:** Nome · CPF · RG · Data nascimento · % participação · Assina · Ativo.

As mensagens com erro de concordância ("já foram informados", "a data atual", "já foi informado" sem ponto) são
copiadas como estão no legado.

### 3.6 Comum às cinco listas

| ID | Regra | Onde |
| :--- | :--- | :--- |
| OP-CL2-01 | Linha nova: id pelo sequencial da classe (`ClienteCartao`, `ClienteReferencia`, `ClienteBem`, `ClienteParente`, `ClienteSocio`, tipo Geral). Alterada: atualiza. Tirada da lista: exclui | servidor, na transação da entidade |
| OP-CL2-02 | Texto só com espaços é gravado como nulo, e os obrigatórios assim vazios caem em CL2-D3 | servidor |
| OP-CL2-03 | Tirar o papel Cliente exclui também as cinco listas, antes do cliente (as FKs para `GLOCLIENTE` impediriam a exclusão) | servidor |
| OP-CL2-04 | A sub-aba Pessoal (parentes) aparece só para pessoa física, e a Sócio só para jurídica. Trocar o tipo de pessoa não apaga a lista escondida: ela continua gravada, como no legado | tela |
| OP-CL2-05 | Lista que não vem no corpo (`null`) não é mexida no servidor; lista vazia (`[]`) exclui todas as linhas | servidor |

## 4. Decisões para aprovação

**CL2-D1 — SPC fica fora, numa tarefa própria.** No plano, o SPC estava entre as seis grades da parte 2. No legado, ele
não fica na tela da Entidade. É uma rotina à parte (`FClienteSPC`, tela de processo, 328 linhas). Cada lançamento é
gravado sozinho, na própria transação, e ao gravar:
- muda a situação SPC do cliente (Normal, Restrição, Negativado);
- na baixa, troca o conceito do cliente pelo parâmetro `ConceitoBaixadoClienteSPC`;
- confere a data de bloqueio do movimento.

Proposta: tirar o SPC da parte 2 e criar a tarefa "Cliente parte 4 — SPC", com spec própria, depois da parte 3
(Filial). O parâmetro `ConceitoBaixadoClienteSPC` entra no manifesto e na matriz PAR nessa tarefa, e não nesta.
Registro no tasks.md.

**CL2-D2 — grade com diálogo.** No legado, as cinco listas são editadas direto na grade (`GridFormEditor`, sem botão de
formulário). Proposta: o mesmo padrão dos telefones e contatos (RV-38b), com uma grade, os botões Incluir, Editar e
Excluir (duplo clique edita) e um diálogo por lista. As colunas da grade são as do legado.

**CL2-D3 — obrigatórios sem mensagem no legado.** Os campos NOT NULL (tipos, nomes, descrição e situação do bem) não
tinham mensagem no legado. Faltar um deles dava erro de banco ao gravar, e o enum vazio (código 0) não existe no
`GLOTIPOENUMERADO`. Proposta: recusar antes, com as mensagens novas das tabelas acima, registradas na matriz como no
RV-38b. O valor do bem vazio grava 0, porque no legado ele é `double` e nunca chega nulo.

**CL2-D4 — regras de repetição desligadas no legado.** Em Referência, Bem e Parente, o método que recusa linha repetida
existe, mas todas as chamadas estão comentadas, então o legado aceita repetidos. Proposta: **não** aplicar, por
fidelidade, e anotar na matriz que o método existe desligado. Cartão e Sócio aplicam, porque lá a regra está ativa.

**CL2-D5 — onde ficam as regras.** O diálogo confere as regras antes de fechar. O servidor confere de novo ao gravar a
entidade (menos VAL-CS-04, que é pergunta), porque a API pode ser chamada sem a tela. VAL-CS-03 no servidor lê o
PAR-03, como no contato. A data atual do servidor é `DateTime.Today`.

## 5. Tela

- Sub-aba "2. Financeiro": a grade "Cartão" substitui o aviso "em migração". Diálogo "Cartão": Tipo (Select, 562) e
  Nome (até 30).
- Sub-aba "3. Referência": grade e diálogo "Referência": Tipo (552), Nome (50), Telefone (30, só dígitos), Data cadastro
  (vem com hoje) e Observação (texto longo).
- Sub-aba "4. Bem e imóvel": grade e diálogo "Bem": Tipo de bem (`Lookup tipoBem`), Descrição (50), Situação (547),
  Valor e Observação.
- Sub-aba "5. Pessoal" (física): grade e diálogo "Parente": Tipo (557), Grau (572), Nome (50), Data nascimento,
  Telefone (30), Renda e Observação.
- Sub-aba "5. Sócio" (jurídica): grade e diálogo "Sócio": Nome (50), CPF (máscara CPF), RG (30), Data nascimento,
  % participação, Assina e Ativo.
- As listas vão junto com a Entidade ao salvar. Saem os avisos "em migração" dessas sub-abas e da grade de cartões. A
  sub-aba Filial continua "em migração" (parte 3).
- Os campos antigos inventados do front (`cliReferencias`, `cliBens`, `cliCartoes`, `cliParentes`, `cliSocios`, com
  colunas que não existem no banco, como bandeira, número e vencimento do cartão) saem e dão lugar às listas novas,
  dentro de `cliente`.

## 6. Testes

- Unidade (servidor): VAL-CC-01..02, VAL-CR-01..02, VAL-CB-01..03, VAL-CP-01..02, VAL-CS-01..03 e 05..07 (CPF com o
  PAR-03 ligado e desligado), OP-CL2-01 (incluir, alterar e excluir na mesma gravação, nas cinco listas), OP-CL2-02,
  OP-CL2-03, OP-CL2-05, e o código de enum fora do grupo recusado (Regra 19).
- CL2-D4: teste que Referência, Bem e Parente repetidos são aceitos.
- Banco real com rollback: mapeamento das cinco tabelas contra `INFORMATION_SCHEMA`; os cinco grupos de enumerado com
  os códigos da §1; gravar um cliente real com uma linha em cada lista, depois alterar e excluir; os sequenciais criados
  no primeiro uso; tirar o papel com listas gravadas.
- Front (lógica dos diálogos): as regras de diálogo de cada lista, OP-CR-01, OP-CP-01, OP-CS-01, a visibilidade
  física/jurídica e o corpo enviado com as listas.
- Trava (raw source): as grades usam `Lookup` no tipo de bem e `useEnumOptions` nos enumerados, sem `MenuItem` com
  código fixo.
