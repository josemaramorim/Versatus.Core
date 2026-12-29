# Spec — Telefones e contatos da Entidade (RV-38b)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-29 (RT-D1..RT-D4 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** RV-38b (tasks.md do MOD-05) · **Data:** 2026-12-29
> **Legado:** `EntidadeTelefone.cs` (204 l), `EntidadeTelefoneLista.cs` (121 l), `EntidadeContato.cs` (415 l),
> `EntidadeContatoLista.cs` (43 l), abas "&2 Telefone" e "&3 Contato" de `FEntidade.cs` (grades `GridFormEditor`,
> l. 5028–5077 e 15340–15362), validação em `Entidade.cs` (l. 230–232), `AcessoGlobalFactory.ValidacaoCpfCnpj`
> (l. 886–897), `VerificaEntidade.EmitirMsgCpfCnpjInvalido`, `GlobalUtil.ValidarDataInformadaDataAtual` (l. 173–184),
> `Funcoes.ValidaEnderecoEmail` (l. 1385) e `ObjetoNegocio.CheckFieldString` (l. 1450)

## 1. Objetivo

Hoje as abas Telefones e Contatos da Entidade mostram "em migração", e o servidor não mexe no que está gravado (trava
de 2026-12-28). Esta tarefa torna as duas listas editáveis, com as regras do legado conferidas ao gravar a entidade.

**Regra 18:** a única FK com cadastro é o Tipo de contato (`GLOTIPOCONTATO`, PX-21, feito). O tipo de telefone é
enumerado (`GLOTIPOENUMERADO`).
**Regra 19:** tipo de telefone = `TelefoneTipo` (tipo enumerado 13). Banco e enum têm os mesmos quatro códigos
(14 Comercial, 15 Residencial, 16 Fax, 17 Celular), então fica `enum`, e o servidor confere o código ao gravar.
**Regra 20:** o tipo de contato usa `Lookup tipo="tipoContato"`. O tipo de telefone é uma lista fixa do enum, não FK de
cadastro, e fica num `Select`.
**Regra 22:** não se aplica. São listas dentro da Entidade, não cadastros próprios.

## 2. Banco (banco de dev)

| Tabela | Coluna | Tipo | Nulo | Observação |
| :--- | :--- | :--- | :--- | :--- |
| `GLOENTIDADETELEFONE` | `IDGLOENTIDADETELEFONE` | int | não | PK, sequencial `EntidadeTelefone` (GLOSEQUENCIAL 55) |
| | `IDGLOENTIDADE` | int | sim | FK `GLOENTIDADE` |
| | `IDTIPOTELEFONE` | int | sim | FK `GLOTIPOENUMERADO` (14..17) |
| | `DDD`, `DDI` | varchar(3) | sim | |
| | `TELEFONE` | varchar(15) | sim | |
| | `OBSERVACAO` | varchar(30) | sim | |
| `GLOENTIDADECONTATO` | `IDGLOENTIDADECONTATO` | int | não | PK, sequencial `EntidadeContato` (GLOSEQUENCIAL 56) |
| | `IDGLOENTIDADE` | int | não | FK `GLOENTIDADE` |
| | `IDGLOTIPOCONTATO` | int | não | FK `GLOTIPOCONTATO` |
| | `NOME` | varchar(50) | não | |
| | `CPF` | varchar(11) | sim | |
| | `RG` | varchar(15) | sim | |
| | `DATANASCIMENTO` | datetime | sim | |
| | `DDI`, `DDD` | varchar(3) | sim | |
| | `TELEFONE` | varchar(15) | sim | |
| | `EMAIL` | varchar(50) | sim | |
| | `OBSERVACAO` | text | sim | |

Sem triggers, e nenhuma tabela aponta para as duas. No dev há 96 telefones, todos do tipo 17. Em todos eles o número
está na **Observação**, com máscara ("(65)9688-5229"), e DDD e Telefone estão vazios: parece dado importado. A grade vai
mostrá-los assim, e gravar a entidade não os recusa, porque a regra de tamanho só confere o Telefone preenchido. Não há
contatos no dev.

## 3. Regras do legado

### 3.1 Telefone (`EntidadeTelefone`, `EntidadeTelefoneLista`, `Entidade.Validate`)

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-TE-01 | Telefone preenchido com menos de 6 ou mais de 14 caracteres. As linhas com problema são listadas (1, 2, ... na ordem da lista) e a entidade não é gravada | "O telefone deve conter no mínimo 6 e no máximo 14 caracteres.\r\nVerifique na(s) linha(s) abaixo:\r\n\r\nLin:{n}\r\n..." | servidor (diálogo também avisa) |
| VAL-TE-02 | Tipo de telefone obrigatório e um dos códigos 14..17 (RT-D3) | nova: "Deve ser informado o tipo do telefone." | diálogo e servidor |
| OP-TE-01 | DDD e DDI só dígitos, até 3 (`Mascara("###")`); Telefone só dígitos, até 15 (`Mascara("###############")`) | — | diálogo |
| OP-TE-02 | Texto só com espaços é gravado como nulo (`CheckFieldString`) | — | servidor |
| OP-TE-03 | Telefone novo: id pelo sequencial `EntidadeTelefone`. Alterado: atualiza. Tirado da lista: exclui | — | servidor, na transação da entidade |

**Grade (ColunaGrade, nesta ordem):** Tipo · DDD · DDI · Telefone · Observação.

### 3.2 Contato (`EntidadeContato`, aba Contato de `FEntidade`)

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-CO-01 | Mesmo tipo de contato com o mesmo nome (sem diferenciar maiúsculas) em outro contato da lista | "Este tipo de contato com o nome já foram informados." | diálogo e servidor |
| VAL-CO-02 | CPF inválido com `AceitaCnpjCpfInvalido` desligado: recusa | "CNPJ ou CPF inválido." | diálogo e servidor |
| VAL-CO-03 | CPF inválido com `AceitaCnpjCpfInvalido` ligado: a tela pergunta. "Não" limpa o CPF, "Sim" mantém | "CPF/CNPJ é inválido. Deseja aceitar assim mesmo ? " | diálogo |
| VAL-CO-04 | Data de nascimento igual ou posterior à data atual | "A data nascimento '{dd/MM/yyyy}' informada deve ser INFERIOR a data atual ({dd/MM/yyyy})." | diálogo e servidor |
| VAL-CO-05 | E-mail preenchido inválido. Aceita vários separados por ";" (expressão de `Funcoes.ValidaEnderecoEmail`) (RT-D2) | "O endereço de e-mail informado '{e-mail}' NÃO está preenchido corretamente." | diálogo e servidor |
| VAL-CO-06 | Tipo de contato e nome obrigatórios: colunas NOT NULL, e o legado não tinha mensagem (RT-D3) | novas: "Deve ser informado o tipo do contato." / "Deve ser informado o nome do contato." | diálogo e servidor |
| OP-CO-01 | CPF só dígitos, até 11 (máscara CPF); DDI e DDD até 3 e Telefone até 15, só dígitos | — | diálogo |
| OP-CO-02 | Texto só com espaços é gravado como nulo (`CheckFieldString`) | — | servidor |
| OP-CO-03 | Contato novo: id pelo sequencial `EntidadeContato`. Alterado: atualiza. Tirado da lista: exclui | — | servidor, na transação da entidade |

As mensagens com erro de concordância ("já foram informados", "a data atual") são copiadas como estão no legado.

**Grade (ColunaGrade, nesta ordem):** Tipo · Nome · CPF · RG · Nascimento · DDI · DDD · Telefone · E-mail. A
Observação fica só no diálogo, como no legado, onde ela é um campo de texto longo.

## 4. Parâmetros (Regra 21)

Entram no manifesto `EntidadeTelefone.cs`, `EntidadeTelefoneLista.cs`, `EntidadeContato.cs` e
`EntidadeContatoLista.cs`. Nenhum deles lê parâmetro diretamente. O contato usa `AceitaCnpjCpfInvalido` (PAR-03, já
`coberto`) por `ValidacaoCpfCnpj` e `VerificaEntidade`, e a linha do PAR-03 ganha os testes do contato nos dois
valores. O total de parâmetros e o teto de lacunas não mudam.

## 5. Decisões para aprovação

**RT-D1 — grade com diálogo.** No legado, o telefone é editado direto na grade, e o contato na grade ou num formulário
da grade. Proposta: as duas abas seguem o padrão dos endereços (RV-38a1), com uma grade, os botões Incluir, Editar e
Excluir (duplo clique edita) e um diálogo "Telefone" e outro "Contato". As colunas da grade são as do legado.

**RT-D2 — defeito do e-mail do contato.** O setter do legado valida o e-mail **antigo** (`email`), não o novo
(`value`). Com isso, um contato novo recusa qualquer e-mail, até um correto, e um contato com e-mail válido não deixa
trocar o e-mail (o novo valor é ignorado em silêncio). Não há contatos no dev para ver o efeito em produção.
Proposta: validar o e-mail **novo**, com a mesma expressão e a mesma mensagem do legado (VAL-CO-05), e registrar como
divergência intencional.

**RT-D3 — obrigatórios sem mensagem no legado.** Tipo e nome do contato são NOT NULL, e o tipo de telefone tem FK para
`GLOTIPOENUMERADO`. O código 0 do enum padrão não existe lá. No legado, faltar um deles dava erro de banco ao gravar.
Proposta: recusar antes, com as mensagens novas de VAL-TE-02 e VAL-CO-06, registradas na matriz.

**RT-D4 — onde ficam as regras.** O diálogo confere VAL-TE-01..02 e VAL-CO-01..06 antes de fechar. O servidor confere
de novo ao gravar a entidade (menos VAL-CO-03, que é pergunta), porque a API pode ser chamada sem a tela. VAL-CO-02 no
servidor lê o PAR-03, como no CPF da entidade (PR #100). A data atual do servidor é `DateTime.Today`, como nos outros
serviços.

## 6. Tela

- Aba "2. Telefones": grade (§3.1), Incluir, Editar e Excluir. Diálogo "Telefone": Tipo (Select com 14..17), DDD, DDI,
  Telefone e Observação (até 30).
- Aba "3. Contatos": grade (§3.2), Incluir, Editar e Excluir. Diálogo "Contato": Tipo (Lookup `tipoContato`), Nome,
  CPF (máscara de CPF, grava só os dígitos), RG, Nascimento, DDI, DDD, Telefone, E-mail e Observação (texto longo).
- As duas listas vão junto com a Entidade ao salvar (uma transação). Sai o aviso "em migração" dessas duas abas, e
  sai a trava delas no servidor. CNAEs e empresas continuam travados (RV-38c).

## 7. Testes

- Unidade (servidor): VAL-TE-01..02, VAL-CO-01..06 (CPF com o PAR-03 ligado e desligado), OP-TE-02, OP-CO-02, e
  OP-TE-03/OP-CO-03 (incluir, alterar e excluir na mesma gravação).
- Banco real com rollback: mapeamento contra `INFORMATION_SCHEMA`; sequenciais `EntidadeTelefone` e
  `EntidadeContato`; gravar uma entidade real com telefone e contato novos, alterados e excluídos; os telefones
  importados do dev (número na Observação) continuam gravando.
- Front (lógica do diálogo): VAL-TE-01..02, VAL-CO-01, 04, 05 e 06, OP-TE-01, OP-CO-01, corpo enviado com as listas.
