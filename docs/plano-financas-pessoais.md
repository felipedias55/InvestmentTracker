# Finanças pessoais — planejamento consolidado

Repriorização de **09/12/2026**: FP-13 permanece adiada. A rodada atual cuida de dependências, CI e atualização do planejamento. A próxima fundação é a base de demonstração e os scripts de teste reutilizáveis; melhorias de performance e tutorial guiado serão feitas depois dessa base. FP-14 a FP-16 continuam no backlog, sem implementação autorizada por este registro.

Decisões consolidadas em **06/11/2026**. Este documento substitui, para este tema, a indefinição do registro inicial em [revisão de cadastros e gastos](revisao-cadastros-e-gastos.md).

Atualização de **15/11/2026**. Cartões de crédito entram na primeira entrega. Cada cartão tem sua moeda (BRL ou USD), e a sua fatura define o horizonte da projeção individual. Correções manuais de registros realizados ficam livres nesta fase.

Atualização de **02/12/2026**. O [desenho técnico da FP-01](#18-desenho-técnico-da-fp-01) detalha os vínculos, as regras iniciais de cálculo e os exemplos de aceite para a primeira entrega.

**FP-02 entregue.** As três bibliotecas, o contexto e a migration inicial de Finanças pessoais estão integrados à API. A rota `GET /api/personal-finance/status` informa se o schema está pronto. A coexistência dos dois históricos foi validada em uma base LocalDB isolada. As funcionalidades financeiras seguem nas próximas tarefas.

**FP-03 entregue.** A área `/personal-finance` carrega sob demanda no Angular. O seletor fica no cabeçalho, acessível também com o menu lateral recolhido. A paleta de Finanças pessoais é **Azul Aço**, com `#3B5876` no tema claro e `#ACC7E1` como acento no escuro. A preferência de ocultar valores é compartilhada entre as áreas.

**FP-04 entregue.** A área **Cadastros** permite criar, editar, consultar e arquivar contas, cartões e categorias. Débito usa o saldo da conta vinculada, pré-pago cria um saldo próprio e cada finalidade de benefício tem saldo restrito. Crédito permite informar limite, fechamento, vencimento e a conta padrão de pagamento, inclusive em moeda diferente. O arquivamento preserva o cadastro para consulta. Contas vinculadas a cartões ativos precisam ter o vínculo alterado ou o cartão arquivado antes do arquivamento da conta.

**FP-05 entregue.** A área **Movimentações** registra receitas manuais, créditos de benefício, resgates, destinações para investimento, transferências e conferências de saldo. Os saldos atuais são calculados por conta. Os totais das contas ativas são apresentados por moeda, com caixa livre e benefícios separados. O histórico mensal evidencia receitas, resgates extraordinários e destinações. Contas arquivadas continuam consultáveis com seu saldo e movimentos anteriores.

**FP-06 e FP-07 entregues em 04/12/2026.** A área **Despesas** permite cadastrar avulsas, parceladas e recorrentes. A consulta mensal inclui competência, cobrança, vencimento e pendências atrasadas. É possível corrigir uma ocorrência, reajustar a série, pausar com uma data de retomada ou encerrar a partir da posição escolhida. Pagamentos, estornos e reembolsos efetivos aparecem em **Movimentações** e recalculam o saldo da conta. Compras e estornos no crédito guardam as datas e os valores para a etapa de faturas.

Em uma despesa recorrente, **Alterar recorrência → Mudar data desta e das próximas** corrige o dia de cobrança ou vencimento a partir da posição escolhida. As datas de ocorrências realizadas e as exceções individuais são preservadas. **Corrigir só esta ocorrência** altera apenas o lançamento selecionado e abre o campo de data com o valor já registrado. Na lista, escolha o mês **por competência** ou **por cobrança ou vencimento**. O mês atual reúne os atrasados fora do recorte em uma seção própria. A regra de data da série usa a migration `AddPersonalFinanceDueRevisions`.

Em **Manutenção de despesas**, escolha uma recorrência e informe a competência a partir da qual a nova regra deve valer. É possível ajustar de uma vez a data inicial de competência, a cobrança ou vencimento, o intervalo, o término, o valor, a categoria e a indicação de estimativa. Uma mudança de mensal para anual usa intervalo de 12 meses. A regra nova substitui regras futuras da série e mantém os campos já registrados em pagamentos, cobranças confirmadas e exceções individuais. Se o término for antecipado, as realizações existentes continuam consultáveis nas suas datas. A tela usa a migration `AddPersonalFinanceRecurrenceMaintenance`.

**FP-08 entregue em 07/12/2026.** Em **Faturas**, selecione o cartão e o mês de fechamento. Gere o ciclo para guardar suas datas e os vínculos das compras confirmadas. **Datas e conferência** permite ajustar fechamento, vencimento e conta prevista, além de informar o total oficial. Cada compra, parcela ou estorno pode ser movido para outro ciclo do mesmo cartão. Encargos, créditos e pagamentos ficam disponíveis para correção na fatura.

Pagamentos parciais preservam o saldo pendente. Na quitação entre moedas, informe o valor quitado na moeda da fatura e o efetivamente debitado na conta. No caixa, a quitação aparece pela data do débito. O crédito excedente segue para o próximo ciclo e a previsão destaca quando falta o equivalente na moeda da conta.

**FP-09 entregue.** Em **Calendário e histórico**, navegue por mês ou ano e selecione um dia para ver seus lançamentos e totais. **Agenda** mostra vencimentos pendentes, incluindo atrasados pela data original. **Competência** mostra o consumo e separa estimativas, estornos e reembolsos. Encargos e créditos avulsos de fatura usam a data de fechamento. **Caixa realizado** mostra o valor efetivo por data e conta, com as duas pontas de cada transferência identificadas.

Os totais ficam por moeda. É possível buscar por nome, estabelecimento ou observação e filtrar por conta, cartão, categoria e **Para revisar**. Ao filtrar por categoria, a agenda e o caixa exibem a fatura ou seu pagamento pelo valor integral quando houver uma compra da categoria. A consulta reaproveita os registros existentes e dispensa migration.

**FP-10 entregue.** Em **Projeção de caixa**, escolha uma data final ou use o vencimento de uma fatura como referência. A data sugerida na visão por conta é 30 dias à frente. Na visão por cartão, a projeção sugere a próxima fatura com saldo previsto ou usa a última pendente atrasada quando só há vencidos. As contas exibem saldo inicial, final, menor saldo e o primeiro dia com falta, com os compromissos daquele dia. O consolidado separa BRL e USD.

A saída simulada afeta somente a conta indicada. Os atrasados entram no saldo projetado de hoje e preservam suas datas originais na consulta. Compromissos sem origem ou sem equivalente válido aparecem como pendências da projeção. A página mostra o primeiro vencimento fora do horizonte, quando houver. A consulta usa os dados existentes e dispensa migration.

**FP-11 entregue em 08/12/2026.** A jornada do cadastro à projeção passou em desktop e celular emulado com a API real e SQL LocalDB. A cobertura inclui centavos no parcelamento, correção de vencimentos, faturas previstas antes da confirmação, pagamentos parciais em BRL e USD e projeção na conta de origem. A comparação antes e depois conferiu os saldos e movimentos da carteira de investimentos. Os 11 testes de integração do módulo também passaram, incluindo as viradas de mês e ano. Veja o [procedimento de testes de ponta a ponta](testes-e2e.md).

**FP-12 entregue.** Em **Orçamento e reservas**, selecione a conta e o mês para configurar limites por categoria. Cadastre reservas com um valor definido e, quando houver uma despesa prevista, vincule a ocorrência correspondente. A margem de segurança é um valor fixo na moeda da conta. A **Projeção de caixa** apresenta a disponibilidade estimada após essas alocações e sinaliza quando uma saída simulada compromete o planejamento. A etapa usa a migration `AddPersonalFinancePlanning`.

## 1. Objetivo principal

Saber quanto se gasta por mês, em quê se gasta e quais compromissos ainda precisam ser pagos. O usuário quer avaliar pessoalmente quais gastos fazem sentido e quanto pode destinar a investimentos sem precisar resgatar dinheiro posteriormente para pagar contas.

Houve meses em que uma estimativa incorreta levou ao uso de recursos de investimentos, especialmente cofrinhos com liquidez, para cobrir despesas. O módulo deve tornar esse risco visível antes da decisão, sem decidir pelo usuário ou movimentar investimentos automaticamente.

As análises e decisões serão feitas pelo usuário. Não haverá integração financeira inicial com a carteira, chatbot decisor ou execução automática de aportes.

## 2. Organização e execução definidas

- Manter **o mesmo repositório e a mesma solution** do InvestmentTracker.
- Criar Finanças pessoais como **módulo separado, com projetos `.csproj` próprios**, dentro dessa solution. Esses projetos serão bibliotecas, não servidores adicionais.
- Continuar iniciando **uma única aplicação backend: `InvestmentTracker.Api`**, pelo Visual Studio.
- Manter **um único frontend Angular**, iniciado pelo `ng serve`, com uma área própria de Finanças pessoais.
- Não exigir outro Visual Studio, segunda API ou segunda aplicação Angular em execução.
- O desenho técnico da FP-01 define os nomes e as referências das três bibliotecas.

Direção: monólito modular, separado nas regras e nos dados e compartilhado na execução. Uma nova solution ou aplicação independente não será criada nesta primeira versão.

## 3. Limites entre os módulos

Finanças pessoais terá contas, cartões, lançamentos, categorias de gasto, compromissos e orçamentos próprios. Não reutilizar entidades de investimento só porque ambas envolvem valores monetários.

Compartilhamento permitido quando fizer sentido: navegação, componentes visuais, formatação, mecanismos de ajuda e infraestrutura técnica. Compartilhar a interface não significa unificar saldos ou significados financeiros.

Inicialmente:

- Uma despesa não cria retirada na carteira, reduz patrimônio externo ou modifica posições.
- Uma receita pessoal não cria aporte nos investimentos.
- Movimentações pessoais não alteram dashboard de investimentos, metas, rentabilidade, fluxos ou fotografias.
- Uma destinação para investimentos registrada aqui não executa uma compra nem registra um aporte no outro módulo.
- Um módulo não altera diretamente as tabelas do outro; comunicação futura deverá usar contratos explícitos.
- Investimentos deve continuar funcionando independentemente do uso do módulo pessoal.

O desenho técnico da FP-01 usa o mesmo banco com schema, contexto e migrations próprios. Os módulos mantêm suas entidades e acessam apenas as próprias tabelas.

## 4. Identidade visual própria

**Decisão explícita do usuário:** embora compartilhe o Angular, Finanças pessoais terá **coloração diferente** da área de investimentos, deixando clara a separação entre os contextos.

O cabeçalho, o menu lateral, os fundos e as superfícies compartilham as cores de Investimentos nos temas claro e escuro. O **Azul Aço** diferencia Finanças pessoais nos botões principais, links e itens ativos do menu. A seleção de área usa a variação suave desse acento.

Requisitos:

- Compatibilidade com temas claro, escuro e sistema existentes.
- Identificação textual persistente de qual área está aberta; não depender somente da cor.
- Ao trocar de área, aplicar o tema contextual sem deixar estilos vazarem para a outra.
- Preservar significados de erro, aviso, sucesso e entrada/saída; cores da identidade não podem confundir esses estados.
- Manter privacidade dos valores, legibilidade, foco, comportamento móvel e componentes compartilhados.

## 5. Mecanismos comuns, sem duplicar funcionalidades

Casos semelhantes compartilharão mecanismos parametrizados, com formulários e nomes adequados ao uso:

| Mecanismo | Aplicações | Parâmetros relevantes |
| --- | --- | --- |
| Lançamento avulso | Compra única, receita eventual, Pix recebido, presente/doação | Direção, valor, conta, categoria, datas e situação |
| Recorrência | Assinatura mensal, anual ou outra despesa periódica | Frequência, intervalo, início, término, vencimento, pausa/cancelamento |
| Sequência limitada | Compra parcelada | Valor total, número de parcelas, primeira cobrança, parcela atual e término |
| Alteração com vigência | Aumento/redução de assinatura ou outro compromisso | Novo valor, vigência e alcance da alteração |
| Realização e correção | Pagamento, recebimento, pagamento parcial, estorno e reembolso | Valor/data efetivos, saldo pendente e vínculo com o registro original |

Conceito orientador: uma definição do compromisso origina ocorrências previstas; cada ocorrência registra sua realização. Calendário, relatórios e projeções usam a mesma base, evitando cálculos paralelos por tipo de despesa.

Não unificar comportamentos distintos à força: parcelas precisam fechar um valor total e terminar; uma recorrência pode não ter término; transferências não são renda/gasto; pagamento de fatura não duplica a compra.

### Entradas: decisão da primeira versão

**Entradas serão registradas manualmente**, pelo valor efetivamente recebido. Isso inclui salário líquido, horas extras, pagamentos recebidos, Pix, presentes e doações. Não calcular salário bruto/líquido, benefícios, descontos, reajustes ou verbas de demissão.

A hipótese anterior de salário recorrente automático não faz parte do escopo inicial. Uma nova entrada não altera as seguintes. A projeção não presume que o próximo salário ou outro recebimento chegará antes de ser registrado.

Pix é meio de movimentação, não necessariamente categoria/origem da renda. Permitir descrever a natureza do recebimento sem obrigar categorias excessivas.

### Despesas recorrentes e reajustes

Suportar mensal, anual e intervalos parametrizados. Uma alteração deve indicar se vale somente para uma ocorrência ou para esta e as próximas, com vigência clara.

Aumento, redução, pausa e cancelamento afetam o futuro conforme sua vigência, sem reescrever cobranças realizadas. Exemplo: assinatura de R$ 30 que passa a R$ 40 em julho mantém os pagamentos anteriores com R$ 30. Definir regra explícita para ocorrências futuras já geradas ou editadas individualmente antes de aplicar alterações em lote.

### Compras avulsas e parceladas

Compra avulsa gera uma única despesa. Parcelamento identifica cada ocorrência como parcela X de Y e termina na última. A soma das parcelas precisa coincidir com o total; diferenças de centavos devem ser distribuídas por regra determinística e apresentada ao usuário.

## 6. Histórico, datas e situações

Separar previsto de realizado. Valor, vencimento e data efetiva podem diferir. Prever pendente, parcialmente realizado, realizado e cancelado, com tratamento de atraso derivado das datas/saldo pendente.

- Distinguir competência, vencimento e data efetiva de pagamento/recebimento.
- Ao realizar um compromisso, atualizar sua realização; não criar outra despesa independente para o mesmo pagamento.
- Permitir correções manuais de registros realizados, inclusive valor, data e categoria, com recálculo dos totais, saldos e faturas afetados. Revisões imutáveis, trilha detalhada e motivo obrigatório podem ser avaliados depois. Reajustar uma recorrência continua sem alterar automaticamente ocorrências passadas.
- Estorno/reembolso não apaga o gasto original e precisa refletir corretamente o dinheiro devolvido.
- Compromissos vencidos não desaparecem ao mudar o mês; pagamentos parciais mantêm o restante pendente.
- Definir regras para dia 29/30/31 em meses menores e para fins de semana/feriados. Datas efetivas sempre refletem o que ocorreu, sem deslocamento silencioso.

## 7. Contas, cartões e recursos disponíveis

O saldo precisa ser controlado **por origem**, não apenas somado em um total utilizável.

| Instrumento | Tratamento |
| --- | --- |
| Conta, carteira ou cartão pré-pago | Saldo próprio disponível, com saldo inicial e data de início |
| Cartão de débito | Meio de pagamento vinculado à conta; não cria um segundo saldo do mesmo dinheiro |
| Cartão de crédito | Limite, fechamento, vencimento e faturas; limite não é dinheiro disponível para investir |
| Cartão de benefício | Um ou mais saldos separados, por exemplo alimentação e refeição. Cada saldo tem finalidade e aceitação restritas, registradas pelo usuário. |

Identificar cada cartão com apelido e, opcionalmente, emissor e bandeira. Permitir distinguir cartões do mesmo emissor pelo apelido. Número do cartão (inclusive últimos dígitos), CVV, PIN, validade e credenciais ficam fora do cadastro inicial. Registrar crédito, débito, pré-pago ou benefício, moeda BRL/USD e os vínculos de conta aplicáveis. Para benefício, registrar créditos e gastos por saldo de finalidade. O usuário escolhe qual saldo usar e o sistema controla sua disponibilidade. Regras de aceitação por estabelecimento ficam para avaliação futura. Disponibilidade de benefício aparece separada do caixa livre para pagar faturas ou investir.

### Proposta inicial para faturas

Cadastrar dia de fechamento, dia de vencimento e conta de pagamento padrão por cartão. Atribuir cada compra a uma fatura pelo dia da compra e pela data de fechamento. Como convenção inicial, uma compra na data de fechamento entra na fatura seguinte. Mostrar a fatura sugerida e permitir corrigir manualmente quando o emissor atribuir a compra a outro ciclo.

O vencimento ocorre na primeira ocorrência do dia configurado após o fechamento. Em meses curtos, usar o último dia do mês. Começar com datas de calendário e permitir ajustar fechamento ou vencimento de uma fatura específica, inclusive por fim de semana ou feriado. Usar a data efetiva ao registrar o pagamento. Parcelas entram em faturas mensais consecutivas a partir da primeira selecionada.

Pagar a fatura reduz o saldo da conta de pagamento. O gasto já está representado pelas compras e parcelas, e apenas o saldo pendente da fatura entra na projeção de caixa. Antecipação de parcelas e regras automáticas por emissor podem evoluir depois. Guardar datas por fatura para que mudar o padrão do cartão afete a geração futura.

Manter totais em BRL e USD separados. Para quitar uma fatura em USD com conta em BRL, a proposta inicial é registrar a quantia quitada em USD e o valor efetivamente debitado em BRL. Antes da quitação, exigir um equivalente manual para projetar naquela conta ou sinalizar projeção incompleta. Cálculos usam os valores registrados, com a moeda da fatura preservada.

Cada despesa e fatura deve indicar a conta de pagamento, quando conhecida. Compromissos sem origem definida precisam ficar visíveis como pendência: não podem ser considerados automaticamente cobertos por qualquer conta.

Transferências entre contas próprias alteram origem e destino sem gerar receita/despesa. Não presumir transferências só porque o consolidado tem dinheiro suficiente. Realocar dinheiro não cria disponibilidade adicional nem elimina reservas e obrigações já assumidas.

Incluir conferência com o saldo real e correções rastreáveis, distinguindo ajuste, renda e despesa. O saldo inicial precisa de data para não representar movimentações anteriores como receitas do período.

## 8. Tipos de saída e categorias

Separar **destino/natureza do dinheiro** de **categoria de consumo**:

- Despesa de consumo: moradia, alimentação, transporte, assinaturas etc.
- Destinação para investimentos: reduz o dinheiro disponível nas contas pessoais, sem contar como consumo e sem integração inicial com a carteira.
- Transferência entre contas próprias: não é receita nem despesa no consolidado.
- Ajustes, estornos e reembolsos: tratamento próprio e rastreável, sem mascarar renda/gasto recorrente.

Recorrente, avulso e parcelado são características do compromisso, não substitutos das categorias de gasto. Evitar somar transferências, compras e quitação de fatura como se fossem despesas diferentes.

O usuário pode cadastrar e escolher suas próprias categorias. Cada gasto tem categoria e meio de pagamento independentes. Seguro do carro e IPVA podem ficar na categoria **Carro**, mesmo sendo pagos por cartões ou contas diferentes. No cadastro, distinguir gasto avulso, parcelado e recorrente. Para recorrência, registrar periodicidade, intervalo e eventual término. Uma assinatura anual repete a cada 12 meses, enquanto uma compra parcelada termina na última parcela.

Um resgate de investimento usado para cobrir despesas poderá ser informado manualmente como origem extraordinária de recursos, separado da renda recorrente. Não haverá lançamento automático no módulo de investimentos. A apresentação deve evidenciar quando o mês dependeu desse recurso.

## 9. Calendário e totais

**Requisito confirmado:** visão de calendário para localizar exatamente as cobranças, com totais do dia, mês e ano.

Duas perspectivas complementares:

1. Agenda prevista: vencimentos, parcelas, cobranças recorrentes, compromissos pendentes e atrasados. Não incluir salário futuro presumido.
2. Realizado: datas e valores efetivos de pagamentos e recebimentos.

Ao selecionar um dia, exibir seus lançamentos e totais. Separar receitas, despesas, destinações para investimentos e transferências, bem como previsto, realizado e pendente; não somar estados do mesmo compromisso como gastos adicionais.

Distinguir “gasto por competência” de “saída de dinheiro por data de pagamento”. Por exemplo, uma compra hoje com fatura no mês seguinte afeta essas visões de formas diferentes. A tela deve informar o critério do total exibido.

Permitir análise por conta/cartão e consolidada, com navegação mensal/anual e compreensão de compromissos futuros. A disposição exata das visões será definida no desenho de UI.

## 10. Orçamento, reservas e análise pessoal

Comparar orçamento por categoria com o realizado e manter a parcela ainda necessária para despesas variáveis, como alimentação e transporte. Considerar despesas futuras, não apenas as já pagas.

Prever reserva para despesas anuais e uma margem de segurança definida pelo usuário. Reservar dinheiro não é gerar uma nova despesa: o pagamento correspondente não pode ser descontado duas vezes.

### Saldo mínimo e fontes variáveis

Configure um saldo mínimo de segurança por conta de pagamento, na moeda da conta, e um orçamento para os gastos variáveis da categoria. Com R$ 5.000 disponíveis, piso de R$ 500 e orçamento de R$ 200, a disponibilidade estimada é R$ 4.300 antes dos demais compromissos. Ao registrar um pagamento dessa categoria, o sistema reduz a parcela de orçamento ainda necessária e reflete o débito no saldo.

Cada mês tem limites próprios. A comparação usa a competência da despesa e mostra, na moeda da conta, o valor já pago, o valor registrado a pagar e a diferença em relação ao limite. Na projeção, os limites dos meses alcançados entram integralmente. Valores já pagos e compromissos que entram no horizonte reduzem o que ainda precisa ser separado pelo orçamento. Despesas fora do horizonte podem continuar protegidas pelo orçamento ou por uma reserva vinculada.

Uma reserva sem vínculo mantém o valor configurado na conta. Uma reserva vinculada deixa de separar a parcela já paga pela conta ou já coberta pelos vencimentos do horizonte. Quando a mesma despesa conta para um orçamento, a parte coberta pela reserva também reduz o orçamento a separar. No cartão, o débito efetivo e o saldo previsto da fatura são distribuídos entre as compras do ciclo para essa comparação. Em moeda diferente, o saldo a pagar entra após informar o equivalente na moeda da conta.

Contas ou cartões pré-pagos abastecidos por transferências têm disponibilidade calculada pelo saldo e pelos movimentos registrados. Uma transferência recebida aumenta o saldo de destino e reduz o de origem, mantendo a renda consolidada. Se a transferência ainda for hipotética, pode ser testada no cenário, com verificação da origem no dia programado. No crédito, separar limite do cartão, orçamento de compras e disponibilidade da conta que paga a fatura. Nos cartões de benefício, considerar cada saldo restrito separadamente.

### Conferência e estimativas aceitas

- Comparar o total calculado da fatura com o total oficial informado pelo usuário e destacar a diferença para revisão.
- Exibir o saldo de faturas atrasadas e parcialmente pagas. Registrar juros e encargos manualmente. Se houver parcelamento da fatura, vincular o saldo financiado ao novo compromisso para que o mesmo principal apareça uma vez na projeção.
- Permitir compromissos com valor estimado, distingui-los dos confirmados e atualizar a mesma ocorrência quando o valor real for conhecido.

Análises pretendidas: gastos por categoria, maiores despesas, evolução mensal/anual, compromissos e diferença em relação ao orçamento. Classificações opcionais como essencial, discricionário ou “quero revisar” são possibilidades de apoio, não julgamento automático do sistema nem campos obrigatórios já aprovados.

O usuário avaliará quais gastos fazem sentido. Não gerar recomendações de compra/venda, cortes obrigatórios ou decisões financeiras automáticas.

## 11. Simulação de uma destinação para investimentos

Antes de registrar a saída, escolher sua **conta de origem** e verificar:

1. A origem possui saldo para aquela saída?
2. Depois dela, conseguirá cobrir seus compromissos nas datas previstas?
3. O planejamento consolidado preservará compromissos, orçamento variável, reservas e margem de segurança?

Exemplo: conta A tem R$ 500, conta B tem R$ 1.000. Destinar R$ 800 a partir da conta A não é possível apenas porque existem R$ 1.500 no total. É necessário reduzir a saída ou registrar uma transferência real antes.

O conceito do cálculo é:

**Recursos disponíveis − compromissos pendentes − orçamento variável ainda necessário − reservas − margem de segurança = disponibilidade estimada antes de investir.**

O cálculo exige alocação sem sobreposição. Despesas pagas já estão refletidas no saldo, e o orçamento considera o restante ainda necessário. Na projeção de cada cartão, a data de referência é o vencimento da fatura selecionada, com a próxima fatura como padrão proposto. Se duas faturas usam a mesma conta, cada projeção também considera os demais compromissos daquela conta com vencimento até a sua data de referência.

Avaliar a projeção **por conta e por data**, inclusive o menor saldo previsto no período, além do consolidado. Um mês pode terminar positivo e ainda faltar dinheiro antes de uma cobrança. Verificar compromissos anuais e parcelas futuras pertinentes, sem dar a entender que uma sobra mensal é livre de todas as obrigações futuras.

Avisos propostos:

- Saldo insuficiente na origem.
- Saída compromete a margem de segurança.
- Saída deixará recursos insuficientes para compromissos registrados, indicando quando/quanto.
- Projeção incompleta por compromisso sem conta ou informação necessária.

Alertas de planejamento inicialmente orientam a decisão. O desenho técnico da FP-01 define como sinalizar saldo negativo e verificar cobertura na conta de origem. Recursos de outras contas ou investimentos dependem de uma movimentação registrada pelo usuário.

A projeção inicial usa dinheiro já registrado, sem assumir entradas futuras. Mostrar essa condição, o horizonte e a completude dos dados. O resultado é estimativa baseada nos registros, não garantia de que todas as despesas foram informadas.

### Revisão e consulta dos lançamentos

Incluir estabelecimento e observação como campos opcionais, busca e filtros no histórico, totais do recorte por moeda e acesso aos lançamentos a partir do resumo por categoria. Permitir marcar um gasto **Para revisar** e arquivar contas, cartões e categorias, preservando sua identificação no histórico e retirando-os das opções de novos lançamentos.

Como incrementos, prever copiar um lançamento para um novo formulário com revisão antes de salvar e dividir uma cobrança entre categorias. No rateio, a soma das categorias deve fechar o valor da compra, que aparece uma vez na fatura. Detalhar edição e estorno antes de implementar o rateio.

### Compras planejadas

Nome provisório da área: **Compras planejadas**. Proponho **Lista de reposição** para itens que voltam periodicamente e **Compras em avaliação** para decisões pontuais, como trocar de computador. Em ambos os casos, a categoria responde onde o gasto entraria no orçamento. A finalidade explica por que comprar, por exemplo reposição, trabalho ou lazer. A prioridade pode ser indicada pelo usuário como essencial, adiável ou opcional.

O item pode entrar na lista apenas com um nome. Categoria, finalidade, prioridade, quantidade, unidade, frequência, prazo, preço estimado e reserva são opcionais. Histórico de preços, vínculo com um gasto e simulação podem ser acrescentados quando úteis. No controle de gastos, a finalidade também é opcional.

Os dois tipos podem usar o mesmo item planejado, com frequência opcional e filtros para reposições e compras em avaliação. O item pode ter uma imagem de referência opcional, escolhida pelo usuário, para identificar a versão ou embalagem desejada mesmo quando a marca não é conhecida. Proposta inicial: uma imagem por item, substituível ou removível, aproveitando a seleção, o recorte e a miniatura do cadastro de ativos. A imagem pertence ao item de Finanças pessoais e pode ser exibida na lista e nos detalhes.

- **Lista de reposição:** cadastrar item, quantidade e unidade, data ou frequência esperada e preço estimado opcional. Ao comprar, associar o item à despesa registrada, por exemplo uma cobrança de supermercado com vários itens. Guardar valor, quantidade e data das compras efetivas para comparar preço por unidade em condições equivalentes. A comparação pode começar pelo último preço pago, mostrando a diferença em valor e percentual. Atualizar a estimativa para compras futuras preserva os preços anteriores.
- **Compras em avaliação:** registrar objetivo, prazo desejado opcional e estimativa editável. Comparar comprar agora ou em outra data, à vista ou parcelado, usando o simulador. A comparação futura usa compromissos e saldos conhecidos e sinaliza períodos com informações insuficientes.
- **Valor desconhecido:** permitir deixar o preço em branco. Se houver compra anterior, oferecer o último preço como sugestão datada. Exibir itens sem estimativa como custo ainda desconhecido na projeção quando fizerem parte do planejamento.
- **Reserva e realização:** propor inclusão explícita no orçamento. Itens de reposição já cobertos pelo orçamento da categoria detalham aquele valor. Uma compra em avaliação pode receber uma reserva própria quando o usuário decidir separar dinheiro. Ao registrar a compra, usar a mesma despesa para realizar o planejamento e atualizar a reserva correspondente. O planejamento por si só mantém a compra como intenção.

## 12. Simulações para decisões específicas

Proposta de ferramenta sob demanda para comparar compra à vista e parcelada. Usar as mesmas regras de calendário, faturas, limites e saldos por conta aplicadas ao cadastro. Mostrar custo total, cobranças afetadas, primeiro aperto, impacto na margem e dados faltantes. O cenário é temporário e a confirmação de um lançamento ocorre no fluxo de cadastro.

Financiamento de carro ou apartamento fica como evolução futura do simulador. A primeira versão pode usar uma proposta informada pelo usuário: entrada, valor financiado, prazo, taxa e encargos conhecidos. Mostrar parcelas estimadas, total desembolsado e impacto da entrada e dos pagamentos no orçamento. Começar com uma parcela informada ou um modelo fixo simples e evoluir para cronogramas de amortização distintos quando necessário. Custos de aquisição e manutenção podem ser lançados no cenário como despesas separadas. Simulações de longo prazo que usem hipóteses de renda devem distinguir essas hipóteses das entradas realizadas do módulo. Deixar explícito quais custos e reajustes foram considerados.

## 13. Crescimento e integração futura

O módulo deve poder crescer, integrar-se ou ser extraído sem que essa mudança seja obrigatória agora. Preservar contratos, IDs, responsabilidade pelos dados e histórico.

Uma integração futura poderá relacionar uma destinação pessoal ao aporte efetivo nos investimentos, evitando duplicidade e distinguindo destinação, transferência e compra. Não criar esse vínculo automaticamente na primeira versão.

Separar depois é mais viável com módulos independentes; ainda exigirá trabalho de API/comunicação, dados, configuração, execução e tratamento de falhas. Integrar aplicações separadas também exigiria esses contratos. Compartilhar entidades/tabelas sem limites torna ambas as mudanças mais difíceis. A estrutura escolhida preserva opções, sem prometer extração sem custo.

## 14. Relação com outros planos

- [Android para uso pessoal](plano-android.md): projeto futuro, com início após a conclusão do controle de gastos. Continuidade com a mesma API e base compartilhada entre computador e celular.

- [Melhorias técnicas](plano-melhorias-tecnicas.md): o desenho modular e a preservação dos contratos devem orientar o desenvolvimento.
- [Tutorial guiado](plano-tutorial-guiado.md): pode explicar este módulo futuramente; não é requisito para que os cálculos funcionem.
- [Chatbot](plano-chatbot.md): iniciativa distinta e opcional; não decide orçamento nem movimenta dinheiro. O tutorial continua priorizado antes do chatbot.

Não reintroduzir ideias, teses ou diário de investimentos, retirados anteriormente dos planos.

## 15. Proposta de arquitetura e persistência

Seguir o padrão do projeto atual, com nomes em inglês e bibliotecas na mesma solution. A proposta é usar `InvestmentTracker.PersonalFinance.Domain`, `InvestmentTracker.PersonalFinance.Application` e `InvestmentTracker.PersonalFinance.Infrastructure`, com as mesmas direções de dependência das camadas existentes. A API atual registra o módulo e hospeda suas rotas, e o Angular carrega a área própria sob demanda.

Usar o SQL Server já adotado pelo projeto, com schema `PersonalFinance`, `PersonalFinanceDbContext` e migrations próprias. Manter configurações EF Core na infraestrutura do módulo. Guardar a moeda de cada valor financeiro, usar decimal para dinheiro e datas de calendário para vencimentos. A proposta mantém os modelos de persistência dos módulos independentes, com referências internas por IDs.

Modelo inicial sugerido:

| Entidade | Responsabilidade |
| --- | --- |
| `Account`, `Card`, `BenefitBalance` | Guardar saldo inicial por conta ou finalidade, identificar instrumento, moeda e configurações de cobrança. |
| `ExpenseCategory`, `Expense`, `ExpenseSchedule` | Categoria livre, gasto e regras de geração avulsa, parcelada ou recorrente. |
| `CreditCardStatement`, `StatementPayment` | Ciclo, data de vencimento, valor pendente e pagamento da fatura com sua conta de origem. |

Começar pela jornada de ponta a ponta com conta, cartão, categorias livres, despesas, fatura, calendário e projeção até o vencimento. Incluir avulsas, parcelas e periodicidade nos critérios da primeira entrega. Entradas seguem manuais. Reusar os mecanismos de ocorrência e realização descritos neste documento. Validar o desenho de orçamentos e reservas em seguida, usando os compromissos do mesmo calendário.

## 16. Pontos ainda a detalhar

- Detalhar antecipação de parcelas e financiamento da fatura na FP-13.
- Confirmar a ordem dos demais incrementos após o primeiro fluxo com cartão.

### Pendências de implementação

| Tarefa | Entrega |
| --- | --- |
| FP-13 | Entregar análises de gastos e tratar antecipação de parcelas e parcelamento de fatura. |
| FP-14 | Simular compras à vista e parceladas com impacto no saldo e nos compromissos. |
| FP-15 | Entregar compras planejadas, lista de reposição e histórico de preços. |
| FP-16 | Permitir copiar lançamentos e ratear compras entre categorias, preservando o total na fatura. |
| Extra | Alinhamento da visão inicial e dos cadastros entregue. A revisão das demais telas continua como evolução de layout. |

A visão inicial segue a estrutura do Dashboard de Investimentos. Mostra saldo livre, receitas, despesas e faturas pelo mês de vencimento, com BRL e USD separados e links nos vencimentos. Em **Faturas**, o seletor de mês se refere ao fechamento do ciclo. **Nova despesa** abre o formulário quando já existe uma categoria ativa. A disponibilidade da base fica em **Referências dos dados** após o carregamento. A área **Cadastros** segue o padrão de Classificações de Investimentos, com páginas próprias para contas, cartões e categorias, busca, paginação e ações por registro.

**Disponível estimado para gastar** considera o saldo atual, vencimentos até o fim do mês, orçamento, reservas e margem de segurança. A estimativa guarda o saldo das faturas que já têm compras confirmadas ou previstas até o fim do mês, mesmo quando o débito ocorre depois. Ao guardar o saldo de uma dessas faturas, o valor correspondente passa a cobrir as mesmas compras no orçamento e nas reservas vinculadas. Faltas de conta de pagamento ou de equivalente deixam a estimativa incompleta. O mesmo cálculo está disponível em **Projeção de caixa** para simular saídas.

## 17. Critérios gerais para a futura implementação

- Manter a rotina de execução: uma API e um Angular.
- Evidenciar qual módulo está ativo, com coloração própria e identificação textual, respeitando os temas existentes.
- Provar que lançamentos pessoais não modificam dados de investimentos.
- Preservar o histórico em reajustes e cancelamentos futuros e recalcular os efeitos de correções manuais.
- Não duplicar despesas entre previsão, pagamento, cartão/fatura, transferência e reserva.
- Validar saldo por origem e projeção por data, não só consolidado.
- Manter entradas manuais e ausência de receita futura presumida.
- Testar parcelas/centavos, virada de mês/ano, recorrências anuais, atrasos, pagamentos parciais, estornos e avisos com exemplos verificáveis.
- Seguir arquitetura, precisão financeira, componentes de UI e testes do projeto; não aplicar migrations na base pessoal sem uma etapa própria autorizada.

## 18. Desenho técnico da FP-01

As regras abaixo servem de base para a implementação da primeira entrega. Os exemplos usam valores fictícios e podem virar casos de teste.

### 18.1 Projetos, persistência e tipos

- Adotar `InvestmentTracker.PersonalFinance.Domain`, `InvestmentTracker.PersonalFinance.Application` e `InvestmentTracker.PersonalFinance.Infrastructure`. Domain contém as entidades e regras de negócio. Application depende de Domain e contém casos de uso, contratos e interfaces de persistência. Infrastructure implementa as interfaces e mantém o EF Core. `InvestmentTracker.Api` compõe os módulos e hospeda os controladores sob `/api/personal-finance`.
- Usar a conexão SQL Server existente com o `PersonalFinanceDbContext`, schema `PersonalFinance` e migrations na Infrastructure do módulo. Configurar `PersonalFinance.__EFMigrationsHistory` e selecionar explicitamente o contexto ao gerar ou aplicar migrations. Validar a criação do schema e a coexistência dos dois históricos na mesma base isolada de teste. As tabelas, as chaves estrangeiras e as dependências de código do módulo ficam dentro de Finanças pessoais, exceto pela composição no host compartilhado.
- Usar `decimal` no .NET e `decimal(19,2)` para valores monetários persistidos. Cada valor tem moeda `BRL` ou `USD`, própria ou determinada por uma referência estável. A moeda da conta ou cartão fica fixa após o primeiro uso. Comparações, saldos e totais operam por moeda. Valores monetários informados com mais de duas casas são rejeitados, e o Angular apresenta os cálculos devolvidos pela API.
- Usar `DateOnly` e SQL `date` para competência, vencimento, início de saldo e data efetiva. Determinar o dia corrente com `TimeProvider` e `America/Sao_Paulo`, seguindo o padrão da API. A data de abertura é inclusiva. Movimentos efetivos têm data entre a abertura da origem ou destino e o dia corrente.
- Carregar `/personal-finance` sob demanda no Angular atual. Identificar a área no menu e no conteúdo e aplicar a paleta contextual dentro da área, inclusive nas sobreposições dos seus componentes. Reusar formatação, privacidade de valores, temas e proteção de formulários existentes. O seletor fica no cabeçalho e a área pessoal usa a paleta Azul Aço.

### 18.2 Registros e vínculos

| Registro | Responsabilidade e vínculo |
| --- | --- |
| `Account` | Identidade do saldo, tipo livre ou restrito, moeda, valor e data de abertura. Conta, carteira e pré-pago têm saldo próprio. Cada benefício tem uma conta restrita, com seus créditos e gastos. |
| `Card` e `BenefitBalance` | Débito aponta para a conta existente, pré-pago para sua conta própria e crédito para sua configuração de ciclo, limite e conta padrão opcional. Cada `BenefitBalance` associa um cartão de benefício a uma conta restrita e descreve finalidade e aceitação. O usuário seleciona esse saldo ao lançar a despesa. |
| `ExpenseCategory` e `Expense` | Categoria livre e definição comum do gasto, com descrição, meio de pagamento e indicação **Para revisar**. Estabelecimento e observação são opcionais. Os dados aplicáveis a cada competência ficam preservados na ocorrência, inclusive a categoria e o instrumento selecionados. |
| `ExpenseSchedule` e `ExpenseOccurrence` | A definição guarda o padrão avulso, parcelado ou recorrente. A ocorrência tem identidade estável na série, competência, data de cobrança, valor previsto, origem quando conhecida e eventuais ajustes individuais. Ocorrências de crédito apontam para a fatura que fornece o vencimento de caixa. |
| `ExpenseSettlement` | Pagamento direto ou devolução efetiva em conta vinculada à despesa. A devolução referencia o pagamento original, direto ou de fatura, quando identificável. Guarda valor, data, moeda e conta efetivos. Suporta várias realizações parciais por ocorrência. |
| `CreditCardStatement`, `StatementEntry` e `StatementPayment` | Fatura identificada por cartão e mês nominal de fechamento, com datas próprias, conta prevista e valor oficial opcional. As entradas da fatura identificam compras, parcelas, créditos e encargos por origem. Cada pagamento registra conta efetiva, data, valor quitado na moeda da fatura e valor debitado na moeda da conta. |
| `CashMovement` | Entrada manual, resgate extraordinário, transferência, destinação para investimentos ou ajuste de conferência. Uma transferência tem duas contas e guarda os dois valores efetivos se as moedas diferirem. Seu efeito nas duas contas é persistido na mesma transação. |

- O saldo de uma conta em uma data é o saldo inicial mais os efeitos de caixa dos movimentos, pagamentos diretos, devoluções em conta e pagamentos de fatura efetivos até essa data. Os registros acima são a fonte desses efeitos. O saldo de abertura vale no início do dia informado. Ajustes de conferência guardam saldo observado, data e diferença registrada, com classificação própria.
- Depois da primeira movimentação, moeda, saldo inicial e data de abertura da conta ficam protegidos. A conferência aplica uma diferença fixa entre o saldo calculado e o observado na data informada. Lançamentos retroativos entram no histórico pela data efetiva e preservam os valores que já foram registrados na conferência.
- Conta de débito, pré-pago e benefício usa a moeda do cartão. Uma conta livre de outra moeda pode pagar uma fatura de crédito com o registro dos dois valores. Contas restritas aceitam apenas créditos e gastos da finalidade registrada e ficam separadas do caixa livre, de transferências entre contas livres, do pagamento de faturas e de destinações.
- Arquivar preserva os vínculos e saldos existentes e retira o cadastro das novas seleções. Compromissos existentes continuam visíveis e podem ser liquidados ou corrigidos. Antes de arquivar um cadastro usado por uma série ativa, identificar as séries afetadas para o usuário ajustar ou encerrar.
- Garantir unicidade de ocorrência por série e posição, de fatura por cartão e mês nominal e de vínculo de compra ou parcela com sua entrada de fatura. Operações que atualizam mais de um registro da mesma realização ou correção são atômicas. Consultar, reabrir ou ampliar um intervalo do calendário produz as mesmas ocorrências para as posições já calculadas.

### 18.3 Competência, recorrência e realização

- A competência da compra avulsa é a data da compra ou do serviço. Cada parcela tem uma competência mensal a partir da primeira competência informada. A interface sugere o mês da compra para a primeira. A atribuição ou mudança de fatura altera o fluxo de caixa previsto e preserva a competência cadastrada. Para recorrências, a data-base de cada ocorrência define sua competência, com vencimento informado ou calculado a partir do padrão da série.
- Uma despesa direta pendente exige uma data de vencimento. Para uma recorrência no crédito, usar a data prevista da cobrança no cartão para sugerir seu ciclo. Ao confirmar a cobrança, registrar a data efetiva e mostrar eventual mudança de ciclo sugerido. O vencimento de caixa continua sendo o da fatura.
- Para parcelas, dividir os centavos inteiros pelo número de parcelas e distribuir um centavo adicional às primeiras até esgotar o resto. Exibir a distribuição ao salvar. Validar que cada parcela tenha ao menos um centavo. Compra parcelada fora do crédito tem vencimentos mensais a partir do primeiro vencimento. No crédito, as parcelas ocupam ciclos mensais consecutivos a partir do primeiro ciclo selecionado.
- Mensal, anual e intervalos de meses usam a data-âncora da série. Se o dia configurado exceder o mês de destino, usar seu último dia e retomar o dia original no próximo mês em que existir. A mesma regra vale para 29 de fevereiro em recorrência anual. Calcular com dias de calendário. Fins de semana e feriados podem ser tratados por ajuste explícito de uma ocorrência ou fatura. A data efetiva usa o dia em que a operação ocorreu.
- Uma edição de **somente esta ocorrência** preserva a identidade da posição e grava a exceção nos campos alterados. **Esta e as próximas** aplica uma nova regra a partir da ocorrência escolhida, pela posição original da série. Mantém os campos das exceções individuais, as ocorrências total ou parcialmente realizadas e os débitos de cartão já confirmados. Mostrar os itens preservados antes de salvar. Pausa suprime posições do intervalo futuro indicado e retomada conserva a âncora. Cancelamento encerra as posições futuras ainda não realizadas ou confirmadas e preserva o histórico e os valores pendentes já assumidos.
- Para despesa direta, o pendente é o valor da obrigação menos a soma dos pagamentos aplicados. A situação deriva dos valores e do cancelamento. Há atraso quando existe saldo pendente e o vencimento antecede o dia corrente. Ao pagar valor acima do previsto por causa de uma mudança real no custo, atualizar o valor da mesma obrigação antes ou no mesmo comando de realização. A devolução em conta diminui o consumo líquido e aumenta o caixa na data efetiva, preservando a compra e sua situação de quitação. Estorno do emissor entra como crédito de fatura, preservando a despesa original.
- Permitir corrigir valor, data e categoria de lançamentos realizados, com recálculo a partir dos vínculos e dos valores corrigidos. Se uma correção mudar a fatura sugerida, mostrar a diferença e oferecer a escolha explícita do ciclo pelo usuário. Pagamentos registrados permanecem associados à fatura que foi paga até que o usuário corrija esse pagamento. Ao corrigir uma operação que tem devolução vinculada, validar que o total devolvido continue compatível com o valor original.
- Registrar fatos ocorridos mesmo quando revelam saldo negativo e sinalizar o valor negativo para conferência. Na simulação, saldo de origem insuficiente impede classificar a saída como coberta. Comprometimento futuro gera aviso com data e valor. Cheque especial e limite do cartão ficam fora do saldo disponível.

### 18.4 Ciclo, conferência e pagamento da fatura

1. Para sugerir o ciclo, usar o primeiro fechamento efetivo estritamente posterior à data da compra. Uma compra na data de fechamento vai para o ciclo seguinte. Permitir selecionar outro ciclo do mesmo cartão. Uma fatura guarda o mês nominal, o fechamento, o vencimento e a conta prevista adotados na sua criação. As mudanças no cadastro do cartão valem para os ciclos ainda sem fatura persistida.
2. Para calcular o vencimento inicial, usar a primeira ocorrência do dia configurado estritamente depois do fechamento, aplicando o último dia de cada mês curto antes de comparar. Ajustes manuais de fechamento preservam a ordem cronológica dos ciclos e exigem vencimento posterior ao fechamento. Ajustes podem mudar sugestões para novas compras. Compras já atribuídas mantêm o vínculo até o usuário confirmar uma reatribuição.
3. Calcular o total da fatura com compras e parcelas confirmadas, encargos, créditos e crédito recebido de ciclo anterior. Mostrar cobranças ainda estimadas separadamente. O total oficial informado serve para conferência no mesmo critério de total da fatura, antes de descontar pagamentos daquele ciclo. Uma divergência fica visível até a correção dos lançamentos ou o registro de um encargo ou crédito que a explique.
4. Subtrair os pagamentos aplicados do total do ciclo. Resultado positivo é saldo a pagar no próprio ciclo, inclusive quando atrasado. Resultado negativo vira crédito para o ciclo seguinte. Na projeção, aplicar a mesma regra em ordem de ciclos, incluindo as cobranças estimadas antes de apurar quanto pagar ou quanto crédito repassar. A linha da fatura é a única saída projetada pelo conjunto das suas compras. A devolução efetiva em conta é registrada na data em que entrou e reduz eventual crédito correspondente ainda disponível na fatura, preservando um único efeito financeiro para cada estorno.
5. Pagamento em moeda diferente exige os dois valores efetivos. Para a projeção, associar um equivalente manual à conta prevista e ao saldo projetado a pagar na moeda da fatura. Após um pagamento parcial ou uma mudança no saldo projetado ou na conta, solicitar o equivalente atualizado do restante. Até lá, a projeção sinaliza que aquela cobrança está incompleta.

### 18.5 Calendário e projeção por conta

| Visão | Critério de inclusão |
| --- | --- |
| **Gasto por competência** | Soma as ocorrências de consumo pela competência, com estimativas identificadas e subtotal próprio. Exibe o gasto bruto e, se houver, o efeito dos estornos e reembolsos no período em que foram registrados. Quitação de fatura e transferências ficam fora do consumo. |
| **Agenda prevista e pendente** | Inclui os vencimentos previstos e confirmados até o fim do mês. Organiza as despesas diretas pelo vencimento e as compras e parcelas de crédito pelo vencimento da fatura, com o saldo projetado da fatura como única obrigação de caixa daquele ciclo. Uma correção que mude o mês do vencimento passa a incluir o saldo a pagar no novo mês. Mantém os atrasados acessíveis com a data de vencimento original. |
| **Caixa realizado** | Exibe débitos e créditos efetivos por data e conta. Separa receitas, pagamentos, destinações, transferências, devoluções e ajustes. Os totais por moeda de itens transferidos ficam identificados separadamente da renda e do gasto. |

- Partir do saldo contabilizado ao fim dos registros do dia corrente. Aplicar, na data escolhida, a saída simulada da conta de origem. Somar por dia os valores pendentes a pagar e deduzi-los do saldo da conta prevista, do dia corrente até a data final inclusive. Para vencidos, considerar o saldo pendente já exigível no dia corrente e mostrar sua data original. Informar saldo inicial, saldo final, menor saldo e primeiro dia com saldo negativo, com valor e compromissos daquele dia. O cálculo usa datas de calendário e saldos ao fim de cada dia.
- Para cartão, sugerir a próxima fatura com cobrança confirmada ou estimada e usar o vencimento da fatura escolhida. Incluir os vencidos e os demais compromissos daquela conta com vencimento até esse dia, inclusive os de outros cartões. Se o ciclo escolhido já venceu, considerar o dia corrente para o cálculo. Em uma projeção por conta sem fatura de referência, sugerir 30 dias corridos após a data-base e permitir alterar a data final. Mostrar o horizonte e o próximo vencimento conhecido fora do intervalo, quando houver.
- Uma despesa sem conta fica em **Origem a definir**. Uma fatura em outra moeda sem equivalente válido fica em **Valor na moeda da conta a definir**. Exibir essas pendências com vencimento e valor original e indicar o resultado como incompleto. Os totais das contas e do consolidado ficam por moeda. Entradas futuras, transferências presumidas, recursos de outras contas, benefícios e limites de crédito ficam fora do caixa disponível para a saída simulada.
- A projeção usa os compromissos registrados e mostra as alocações de orçamento, reservas e margem de segurança por conta. A simulação é somente leitura. O registro de uma destinação é um comando separado no módulo pessoal.

### 18.6 Exemplos de aceite

| Cenário | Resultado esperado |
| --- | --- |
| Cartão fecha dia 20 e vence dia 5. Compras em 19/12/2026 e 20/12/2026. | A primeira cai na fatura com fechamento em 20/12 e vencimento em 05/01/2027. A segunda segue para o fechamento de 20/01 e vence em 05/02/2027. As duas compras avulsas têm competência em dezembro. |
| Cartão fecha dia 25 e vence dia 31. Ciclo de fevereiro de 2027. | A data inicial é 28/02, mesmo sendo domingo. Se o emissor vencer em 01/03, o usuário ajusta essa fatura específica. |
| São três parcelas de uma compra de R$ 100,00. O primeiro ciclo selecionado fecha em dezembro. | Dezembro recebe R$ 33,34 e janeiro e fevereiro recebem R$ 33,33 cada. A soma é R$ 100,00 e a sequência termina em fevereiro. |
| Recorrência mensal com âncora no dia 31. A cobrança de fevereiro tem valor editado individualmente. | Em 2027, a sequência de datas passa por 31/01, 28/02 e 31/03. Um reajuste de série preserva o valor editado de fevereiro e os pagamentos já feitos. A retomada após uma pausa conserva o dia 31 como âncora. |
| Recorrência anual com início em 29/02/2028. | As próximas cobranças ocorrem em 28/02/2029, 28/02/2030, 28/02/2031 e 29/02/2032. |
| Despesa direta de R$ 100,00 com vencimento em 10/12. Pagamento de R$ 40,00 em 10/12 e devolução efetiva posterior de R$ 10,00 desse pagamento. | A partir de 11/12, há R$ 60,00 pendentes e atrasados. O efeito líquido no caixa é saída de R$ 30,00 após a devolução. Os três valores têm vínculos distintos com a mesma obrigação. |
| Compra de R$ 200,00 em dezembro no crédito, fatura em janeiro e quitação de R$ 200,00 em janeiro. | Consumo de R$ 200,00 por competência em dezembro e saída efetiva de R$ 200,00 em janeiro. A fatura quitada deixa de ter saldo projetado. |
| Duas faturas usam uma conta com R$ 1.000,00. A primeira vence dia 5, com R$ 450,00, e a segunda vence dia 10, com R$ 400,00. Há uma despesa direta de R$ 100,00 no dia 8 e simula-se destinar R$ 200,00 hoje, antes dos vencimentos. | A projeção até o dia 5 termina em R$ 350,00. Até o dia 10, a saída simulada gera o primeiro saldo negativo de R$ 150,00 no dia 10. O cálculo inclui a primeira fatura e a despesa direta. |
| Fatura de US$ 100,00 paga por conta em BRL. Quitação parcial de US$ 40,00 com débito efetivo de R$ 220,00. | A conta perde R$ 220,00 no dia do pagamento e a fatura mantém US$ 60,00 pendentes. A projeção fica incompleta até o usuário informar o equivalente para esses US$ 60,00. |
| Fatura de R$ 90,00 já paga. O emissor lança um estorno de R$ 90,00 no ciclo seguinte, que contém R$ 60,00 em novas compras. | O ciclo com estorno tem R$ 0,00 a pagar e leva R$ 30,00 de crédito para o ciclo posterior. O pagamento anterior permanece no caixa realizado e o estorno não gera crédito na conta bancária. |
| Uma fatura tem crédito de R$ 30,00 e uma cobrança de R$ 20,00 ainda estimada. A fatura seguinte tem débito confirmado de R$ 40,00. | Na projeção, a estimativa consome R$ 20,00 do crédito e a fatura seguinte exige R$ 30,00. Na visão confirmada, o crédito repassado ainda é de R$ 30,00. |
| Conta A tem R$ 500,00 e conta B tem R$ 1.000,00. A conta A é a origem de uma saída simulada de R$ 800,00. | A conta A tem falta imediata de R$ 300,00, ainda que o total das duas contas seja de R$ 1.500,00. |
