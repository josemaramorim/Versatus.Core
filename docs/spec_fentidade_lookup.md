# Spec — Entidade: campos de FK das abas de papel (F1b, E5-T09b0c2)

> **Versão:** 1.0 — aprovada pelo usuário (2026-12-28; EL-D1 = corrigir nesta tarefa; EL-D2 = só aviso)
> **Tarefa:** E5-T09b0c2 · **Branch:** `feat/front-entidade-lookup`
> **Regras:** 18 (FK antes do formulário), 19 (enumerado banco ou enum), 20 (FK = `Lookup`)

## 1. O que a análise encontrou

### 1.1 As abas de papel não são gravadas
`EntidadeCadastroConfig.mapFormToBackend` envia ao servidor só os dados gerais: nome, apelido,
e-mails, home page, observação, inscrições, ativo, tipo de pessoa, CPF/CNPJ/RG, os indicadores
de papel (`Is*`), endereços, contatos, CNAEs e telefones. `SalvarEntidadeDto` não tem nenhum
campo das abas Cliente, Fornecedor, Transportadora, Funcionário, Filial, Obra nem dos papéis
comuns. Tudo o que o usuário preenche nessas abas é descartado ao gravar.

### 1.2 As opções de FK dessas abas são inventadas
Cerca de 77 opções estão fixas no código ("Rota Nordeste", "Rota Sul", vendedores, portadores,
condições, centros de custo, tabelas de preço, operações...). Não vêm do banco (RV-29).
Campos afetados:

| Aba | Campos de FK |
| :--- | :--- |
| Cliente | rota de venda, rota de entrega, área de venda, categoria, conceito, vendedor, portador, condição de pagamento, rota de cobrança |
| Papéis comuns | categorias (representante, comissionado, financeira, outro, prospecto, intermediador), usuário vinculado, agência, cliente responsável |
| Filial | CNAE de serviço fiscal, código de serviço fiscal, carteira digital, classificação industrial |
| Fornecedor | categoria, condição de pagamento, centro de custo, projeto |
| Informações gerais | CNAEs, empresas |
| Obra | cliente, tabela de preço, categoria, centro de custo, projeto, operações de atendimento e devolução |
| Transportadora | categoria |

Também há enumerados com valores inventados (sexo, estado civil, regime tributário, situação
SPC, tipo de frete, tipo de salário etc.), que precisam da conferência da Regra 19.

### 1.3 Defeito: gravar a entidade apaga os dados do papel
`EntidadeService.ProcessarPapeisAsync` chama `AtualizarAsync` dos papéis já existentes
(Cliente, Fornecedor, Funcionário, Transportadora) com um DTO quase vazio (`Ativo = true`,
`LimiteCredito = 0`). Os serviços de papel copiam todos os campos do DTO para a linha. Resultado:
alterar uma entidade que já é cliente zera limite de crédito, categoria, conceito, profissão,
situação SPC e o resto da linha de `GLOCLIENTE`; o mesmo vale para fornecedor (categoria,
condição), funcionário (CTPS, CNH, PIS...) e transportadora (RNTRC, tipos). No banco de dev
nenhum dos 383 clientes e 95 fornecedores tem esses campos preenchidos, então o efeito não
aparece hoje; numa base real a perda seria imediata.

## 2. Escopo proposto

| Item | O que muda |
| :--- | :--- |
| EL-01 | **Corrigir o defeito 1.3.** Papel marcado e já existente: não regrava a linha (só reativa se estiver inativa). Papel novo: cria como hoje. Papel desmarcado: mesmo comportamento de hoje. Teste por papel, mais um teste no banco de dev com rollback provando que os campos do cliente sobrevivem à gravação da entidade. |
| EL-02 | **Abas de papel sem gravação ficam só com aviso.** Os campos não persistidos das abas de papel saem da tela; no lugar, cada aba mostra "Dados de <papel> ainda em migração — não são gravados por esta tela." O papel continua sendo marcado/desmarcado nos Papéis corporativos. Nenhuma opção inventada fica na tela. |
| EL-03 | **Campos gerais que já gravam:** os que forem FK passam a `Lookup` (Regra 20); os enumerados conferidos pela Regra 19 (lista do banco quando houver). |
| EL-04 | **Caixa dos Papéis corporativos:** fundo transparente, só com a borda (`index.tsx:528`), para acompanhar a aba, o diálogo e o tema claro. |
| EL-05 | **Registro:** cada aba de papel vira uma tarefa futura própria (backend do papel + tela, com as FKs pela Regra 18). Entram como RV-31..RV-37, uma por aba, com as FKs que cada uma exige e se existem no sistema novo. |

Fora do escopo: o backend das abas de papel, os cadastros das FKs delas (rota, área, conceito,
vendedor, categoria, centro de custo, projeto...), a situação e o recado da entidade (F3) e a
lupa (F2, a próxima tarefa).

## 3. Dúvidas para o usuário

- **EL-D1:** aprovar a correção do defeito 1.3 nesta tarefa (proposto) ou numa branch `fix/` separada antes.
- **EL-D2:** abas de papel só com aviso (proposto) ou manter os campos visíveis, desabilitados, sem opções.

## 4. Diferenças em relação à versão aprovada

- **EL-01:** papel marcado e já existente não é tocado (não há reativação: desmarcar o papel exclui a
  linha, então uma linha inativa só viria de dado antigo). A prova é por teste de unidade
  (`EntidadePapeisTests`, 4 casos: existente marcado não regrava; novo cria; desmarcado exclui;
  inexistente desmarcado não faz nada). O teste no banco de dev com rollback não foi feito: exigiria
  montar o serviço da entidade inteiro com os serviços de papel sobre o banco real.
- **Achado extra, corrigido:** a tela enviava `isAgenciaBancaria`, `isInstituicaoFinanceira` e
  `isIntermediadorComercial`; o `SalvarEntidadeDto` lê `IsAgencia`, `IsFinanceira` e
  `IsIntermediador`. Gravar desmarcava esses três papéis. Passou a enviar os nomes do DTO, com teste.
- **EL-03:** nenhum campo geral que o servidor grava é FK, então nada mudou ali. Os campos gerais não
  gravados ficaram registrados (RV-38, RV-39).
- **Achados registrados, fora do escopo:** RV-38 (endereços com nomes que o DTO não lê; contatos,
  telefones e CNAEs não enviados) e RV-39 (enumerados fixos de Dados gerais).
