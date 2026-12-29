# Spec — Endereços da Entidade (RV-38a)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-29 (EN-D1..EN-D6 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** RV-38a (tasks.md do MOD-05) · **Data:** 2026-12-29
> **Legado:** `EntidadeEndereco.cs` (768 l), `EntidadeEnderecoLista.cs` (144 l), `Endereco.cs` (352 l, base de CEP),
> `FEntidadeEndereco.cs` (128 l), `User control/EnderecoEditor.cs` (710 l), aba "&1 Endereço" de `FEntidade.cs`
> (l. 19486–19655), validação em `Entidade.cs` (l. 276–282), `FCadastroBairroCidade.cs` (353 l)

## 1. Objetivo

Hoje os endereços da Entidade só podem ser consultados. Uma trava de 2026-12-28 impede que salvar a entidade os apague
ou estrague. Esta tarefa torna os endereços editáveis como no legado: uma grade na aba Endereço, com Incluir, Editar e
Excluir; um diálogo do endereço; o preenchimento pelo CEP; e as regras da lista conferidas ao gravar a entidade.

**Regra 18:** as FKs já têm cadastro: Cidade, Bairro e Tipo de logradouro (PX-20a/b). A base de CEP (`GLOENDERECO`)
não é FK do endereço da entidade e não tem tela no legado; ela é só lida (EN-D2).
**Regra 22:** não se aplica. Os endereços são uma lista dentro da Entidade, não um cadastro próprio.

## 2. Banco (`GLOENTIDADEENDERECO`, banco de dev)

| Coluna | Tipo | Nulo | Observação |
| :--- | :--- | :--- | :--- |
| IDGLOENTIDADEENDERECO | int | não | sequencial `EntidadeEndereco` (hoje 476 = maior id) |
| IDGLOENTIDADE | int | não | |
| IDGLOCIDADE | int | não | FK Cidade |
| IDGLOTIPOLOGRADOURO | int | não | FK Tipo de logradouro |
| IDTIPOENDERECO | int | não | 10 Comercial/Residencial, 11 Cobrança, 12 Entrega, 327 Correspondência (GLOTIPOENUMERADO pai 9, já no `EnderecoTipo`) |
| IDGLOBAIRRO | int | sim | FK Bairro |
| LOGRADOURO | varchar(60) | não | |
| NUMERO | int | sim | os 476 do dev estão nulos |
| COMPLEMENTO | varchar(60) | sim | |
| CEP | varchar(8) | não | só dígitos (o legado mostra com a máscara de CEP) |
| CAIXAPOSTAL | varchar(10) | sim | |
| ATIVO, ENDERECOCOMPLETO, PADRAO | smallint | não | |

Dados do dev: 476 endereços, todos Comercial/Residencial e ativos, 408 sem bairro. 2 das 478 entidades não têm
endereço. Referências ao endereço: VENDOCUMENTO (4 colunas), CTEDOCUMENTO (5), NFSDOCUMENTO e COMRECEBIMENTO.

**Mapeamento a corrigir:** a coluna `ENDERECOCOMPLETO` não está mapeada (RV-38). Também falta pôr `Logradouro` e
`Cep` como obrigatórios, porque são NOT NULL.

## 3. Regras do legado

### 3.1 Diálogo do endereço (`FEntidadeEndereco` + `EnderecoEditor`)

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-EN-01 | Entrega marcado como padrão precisa estar ativo | "Para o endereço do tipo 'Entrega' definido como padrão, este endereço deve estar ativo. Verifique." | tela + servidor |
| VAL-EN-02 | Logradouro com pelo menos 1 caractere | "O logradouro deve conter no mínimo 1 caractere." | tela + servidor |
| VAL-EN-03 | Sem bairro e `AcaoBairroEntidade` = BloquearSalvar: recusa | "Deve ser informado o bairro." | tela |
| VAL-EN-04 | Sem bairro e o parâmetro em Avisar ou sem valor (vale 0, que o legado trata como Avisar): avisa e aceita | "É aconselhável informar o bairro." | tela |
| VAL-EN-05 | Bairro de outra cidade: recusa a escolha | "O bairro '{0}' informado NÃO pertence a cidade selecionada." | tela (a busca já filtra pela cidade) + servidor |
| VAL-EN-06 | Cidade, Tipo de logradouro e CEP obrigatórios (colunas NOT NULL) | "O campo {título} é obrigatório" | tela + servidor |
| VAL-EN-07 | Tamanhos: logradouro 60, complemento 60, CEP 8, caixa postal 10 | VAL-CD-01 | tela + servidor |
| OP-EN-01 | Novo endereço: ativo, Comercial/Residencial, não padrão. Com `SugerirCepFilialEnderecoEntidade` ligado, copia o CEP do endereço comercial da filial logada, ou a cidade se não houver CEP, e aplica OP-EN-03/04 | — | servidor (`GET .../endereco/novo`) |
| OP-EN-02 | Trocar o tipo de endereço desmarca Padrão. O "Padrão" só aparece com o tipo Entrega | — | tela |
| OP-EN-03 | Trocar o CEP (não vazio): procura na base (EN-D2). Achou o endereço: preenche cidade, tipo de logradouro, logradouro, bairro (o inicial) e complemento. Achou só a cidade: preenche a cidade. Nada: mantém | — | servidor (`GET .../endereco/cep`) |
| OP-EN-04 | Trocar a cidade: limpa o bairro. Se o CEP estiver vazio, preenche o CEP da base ou o CEP da cidade | — | servidor (mesma rota) |
| OP-EN-05 | Nos dois casos, tipo de logradouro vazio recebe `TipoLogradouroPadrao` | — | servidor |
| OP-EN-06 | Sem cidade e sem CEP, os campos do logradouro ficam travados (tipo, logradouro, número, complemento, bairro, caixa postal) | — | tela |
| OP-EN-07 | Cancelar o diálogo desfaz as mudanças daquele endereço | — | tela |

### 3.2 Lista e gravação (`EntidadeEnderecoLista.ValidarEnderecoEntidade`, `EntidadeEndereco`, `FEntidade`)

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-EN-10 | Ao gravar a entidade, é obrigatório um endereço Comercial/Residencial ativo | "Deve ser informado endereço do tipo 'Comercial/Residencial' e ativo." | servidor |
| VAL-EN-11 | Só um Comercial/Residencial ativo | "Deve ser informado apenas um endereço do tipo 'Comercial/Residencial'." | servidor |
| VAL-EN-12 | Só um Entrega padrão ativo | "Deve ser informado apenas um endereço do tipo 'Entrega' marcado como padrão." | servidor |
| VAL-EN-13 | Endereço ativo sem bairro: BloquearSalvar recusa; Avisar ou sem valor grava e devolve o aviso; NaoValidar não confere | "Deve ser informado bairro para o(s) endereço(s) ." / aviso "Para esta entidade, é recomendável que seja informado o bairro no(s) endereço(s)." | servidor |
| VAL-EN-14 | Excluir endereço já usado numa venda: recusa (só inativar ou incluir outro) | "O endereço selecionado não pode ser excluído.\r\nEste endereço já sendo utilizado na venda, portanto SOMENTE é possível INATIVAR ou INSERIR novo endereço." | servidor (EN-D5) |
| VAL-EN-15 | Editar sem endereço selecionado | "Deve ser selecionado um endereço para ser editado." | tela |
| OP-EN-10 | Ao gravar: `ENDERECOCOMPLETO` = tem bairro **e** o logradouro tem ao menos um caractere letra ou número (`Funcoes.VerificarStringCaracterValido`) | — | servidor |
| OP-EN-11 | Logradouro gravado sem espaços nas pontas | — | servidor |
| OP-EN-12 | Endereço novo: id pelo sequencial `EntidadeEndereco`. Alterado: atualiza. Tirado da lista: exclui (VAL-EN-14) | — | servidor, na transação da entidade |

As mensagens com erros de português ("já sendo utilizado", o espaço antes do ponto em VAL-EN-13) são copiadas como
estão no legado.

**Grade (ColunaGrade do legado, nesta ordem):** A (ativo) · Endereço (tipo) · CEP · Tipo · Logradouro · Número ·
Complemento · Cx. postal · Bairro · Cidade · Estado.

## 4. Parâmetros (Regra 21)

Entram no manifesto `EntidadeEndereco.cs`, `EntidadeEnderecoLista.cs`, `Endereco.cs`, `FEntidadeEndereco.cs`,
`User control/EnderecoEditor.cs` e `FCadastroBairroCidade.cs`. Isso traz três parâmetros novos, que ficam cobertos
nesta tarefa:

| Parâmetro | Tipo | Valor no dev | Testes |
| :--- | :--- | :--- | :--- |
| `TipoLogradouroPadrao` | Lookup ITipoLogradouro | 159 (empresa 1) | informado (vazio vira 159) e ausente (fica vazio) |
| `AcaoBairroEntidade` | TipoValidacaoCampo | sem valor | NaoValidar, Avisar, BloquearSalvar e sem valor (= Avisar), no servidor e na tela |
| `SugerirCepFilialEnderecoEntidade` | Booleano | sem valor (= falso) | ligado (copia o CEP da filial) e desligado |

O teto de lacunas não sobe: os três entram como `coberto`.

## 5. Decisões para aprovação

**EN-D1 — dividir a tarefa.** O cadastro rápido de cidade e bairro a partir do endereço (`FCadastroBairroCidade`,
CB-D4) é uma tela própria, com regras de país e "EXTERIOR". Proposta: RV-38a1 = esta spec, sem o cadastro rápido;
RV-38a2 = cadastro rápido, com spec própria. Até a RV-38a2, os botões "+" da cidade e do bairro não aparecem, e a
cidade e o bairro novos são cadastrados pelo botão Info do Lookup (Regra 20), que já existe.

**EN-D2 — base de CEP (`GLOENDERECO`).** É uma tabela de referência com 1,17 milhão de linhas, sem tela no legado e sem
índice no CEP. Proposta: entidade só de leitura (`Endereco`) e a rota
`GET /api/Entidade/endereco/cep?cep=&idCidade=`, que reproduz `Endereco.GetEndereco` (primeiro a cidade pelo id ou
pelo CEP, depois o endereço) e devolve o que OP-EN-03/04/05 preenchem. Sem índice novo (schema-first). Se a consulta
ficar lenta, registro um RV para um índice, com a sua aprovação.

**EN-D3 — onde ficam as regras.** O diálogo confere VAL-EN-01..07 antes de fechar, como o legado. O servidor confere
todas de novo ao gravar a entidade (VAL-EN-01, 02, 05..07, 10..14), porque a API pode ser chamada sem a tela. As
regras da lista (VAL-EN-10..13) só no servidor, como no legado. O aviso do bairro (VAL-EN-13) volta com a resposta e
aparece depois de gravar, como o aviso do CPF/CNPJ.

**EN-D4 — `EnderecoService` atual.** Ele não é usado e tem regras que não existem no legado ("O número deve ser maior
que zero", "O CEP deve conter exatamente 8 dígitos"), lançando exceção em vez de usar o Result. Proposta: apagar o
serviço e os testes dele, trocar por um serviço novo com as regras desta spec, e registrar o achado em
`specs/decisoes/ALUCINACOES-DETECTADAS.md`.

**EN-D5 — exclusão de endereço em uso.** O legado confere só a venda (VENDOCUMENTO, quatro colunas), na tela. Outras
tabelas (CTe, NFS-e, recebimento) também apontam para o endereço, e no legado a exclusão delas daria erro de banco.
Proposta: o servidor confere a venda com a mensagem do legado (VAL-EN-14). As outras referências caem na FK do banco,
traduzida para a mensagem padrão de registro em uso. Nos dois casos a entidade não é gravada.

**EN-D6 — entidades sem endereço.** Com VAL-EN-10, gravar uma entidade passa a exigir um endereço Comercial/Residencial
ativo, como no legado. No dev, 2 entidades não têm endereço: para gravá-las, o usuário terá de incluir um.

## 6. Tela

- Aba "Endereço" da Entidade: grade com as colunas de §3.2 e os botões Incluir, Editar e Excluir (duplo clique edita).
- Diálogo "Endereço": Tipo de endereço, Ativo, Padrão (só com Entrega) · CEP (máscara 99999-999, grava só os
  dígitos), Cidade (Lookup `cidade`), Estado e País (só leitura, da cidade) · Tipo de logradouro (Lookup
  `tipoLogradouro`), Logradouro, Número, Complemento, Bairro (Lookup `bairro` filtrado pela cidade), Caixa postal.
- A lista inteira vai junto com a Entidade ao salvar (uma transação). Tirar a trava de 2026-12-28.

## 7. Testes

- Unidade (servidor): cada VAL-EN e OP-EN acima; os três parâmetros em todos os valores (§4); OP-EN-12 (incluir,
  alterar, excluir na mesma gravação).
- Banco real com rollback: mapeamento contra `INFORMATION_SCHEMA` (inclui `ENDERECOCOMPLETO`); sequencial
  `EntidadeEndereco`; consulta de CEP real da base; gravar uma entidade real com endereço novo, alterado e excluído;
  exclusão recusada de um endereço usado numa venda (UPDATE com rollback, por último).
- Front (`schema.test.ts`/lógica): VAL-EN-01..07 e 15, OP-EN-02, 06 e 07, corpo enviado com a lista.
