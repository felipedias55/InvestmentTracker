# Plano de evolução do simulador por ativo

O simulador reserva o valor de FIIs e REITs e calcula os aportes em ações pelo restante. O cadastro por empresa permite considerar concentração, desvio da meta e candidatas aprovadas antes de sugerir uma compra.

## Tarefas

- [x] Usar reservas fixas e excluir FIIs e REITs da base do restante pela classificação do tipo. Reutilizar as regras existentes de reserva e exclusão por categoria.
- [x] Cadastrar meta, tolerância e teto por empresa. Permitir agrupar tickers da mesma empresa e mostrar o peso atual agregado.
- [x] Cadastrar candidatas com aprovação e entrada mínima na moeda-base.
- [x] Calcular o aporte por ativo considerando os desvios de categoria, setor e empresa, respeitar os tetos e conservar o orçamento até o centavo.
- [x] Comparar o plano por grupos, as posições atuais e o cenário que inclui candidatas aprovadas. Mostrar valores, pesos projetados e motivos das sugestões.
- [x] Validar casos de teto, orçamento pequeno, combinação sem candidato e câmbio indisponível. Permitir salvar o cenário escolhido e acompanhar as compras realizadas.
- [x] Acrescentar faixa de compra manual na moeda da cotação, data de revisão da tese e tratamento de cotação ausente ou antiga.
- [x] Avaliar as fontes de fundamentos e definir quais dados guardar para testes históricos.
- [ ] Medir o resultado com aportes reais após cadastrar a estratégia e acumular planos executados.
- [ ] Integrar fundamentos e histórico de preços com dados disponíveis em cada data.

## Passo a passo para a Carteira Principal

1. Selecione a **Carteira Principal** e abra **Simular aporte → Configurar estratégia**. Carregue sua configuração salva **Imobiliário fixo + metas**, confirme **Usar estratégia nesta simulação** e mantenha **Metas de categoria e setor** no campo **Distribuir o restante**.
2. Confira **R$ 200 para FIIs** e **R$ 200 para REITs** em **Reserva → Valor fixo** e mantenha as duas categorias excluídas da base do restante. Marque **Excluir FIIs e REITs do restante pelo tipo de ativo** para que a exclusão também siga o tipo do ativo. Confira em **Metas** se os conjuntos de categoria e setor somam 100%. Mantenha os pesos que deseja usar nos gráficos.
3. Em **Metas por empresa e lista de acompanhamento**, clique em **Adicionar regra por empresa** e escolha um ticker. Como primeiro teste, use **ITUB4 com meta de 10%, tolerância de 1 p.p. e teto de 12%**. Cadastre outras empresas conforme a tabela abaixo. Se houver mais de um ticker da mesma empresa, use **Vincular ticker da mesma empresa**.
4. Para testar uma posição nova, cadastre o ticker em **Ativos** com categoria, setor, moeda e tipo adequados. Selecione **Adicionar candidata** na estratégia, marque **Aprovada para simular** e informe uma **Entrada mínima** em reais, se desejar. Uma meta por empresa para essa candidata é opcional.
5. Para usar também o preço, selecione **Adicionar faixa de compra**. Preencha o **Preço máximo** na moeda indicada e, opcionalmente, o **Preço mínimo** e a data **Revisar tese até**. Preencha **Preço observado** e **Data do preço observado** juntos. A compra fica em revisão se a faixa estiver sem cotação, se o preço estiver fora dela, se a cotação tiver mais de 7 dias corridos ou data futura, ou se a revisão tiver vencido. Você pode começar usando somente as metas e preencher as faixas depois.
6. Clique em **Salvar como estratégia padrão** e conclua a configuração. No valor do aporte, inclua as duas reservas. Por exemplo, **R$ 1.400** deixam **R$ 1.000** para a distribuição do restante. Clique em **Simular aporte**.
7. Em **Comparar cenários de aporte**, verifique o **saldo sem distribuição**, os **desvios projetados** e o **peso das empresas**. Abra **Posições atuais** e **Com candidatas** para conferir como cada alternativa trata Itaú e o déficit de Financeiro. Troque o valor do aporte e simule de novo para ver quando a entrada mínima passa a caber.
8. Em **Planejado × realizado**, clique em **Salvar plano de aporte**, escolha o **Cenário para acompanhar** e defina o período. Depois que houver uma compra registrada em **Compras e vendas**, vincule-a à linha correspondente. O acompanhamento conserva os três cenários da data da simulação. Nas linhas por ativo, o vínculo exige o ativo e a moeda da sugestão. Nas reservas e no plano por grupos, ele usa categoria, setor e moeda.

O peso mostrado no cadastro por empresa usa o valor na moeda-base das posições abertas de **tipo geral**. Na Carteira Principal isso corresponde ao bloco de ações. Se faltar conversão para uma posição desse bloco, o peso aparece como indisponível.

## Como interpretar a comparação

- Os cenários são alternativas para o mesmo orçamento. A comparação usa as mesmas metas normalizadas de categoria e setor e conserva as reservas comparáveis. As reservas precisam estar fora do bloco de ações e caber nos tetos sem depender da distribuição do restante.
- O cálculo por ativo busca combinações com margem simultânea na categoria e no setor. Considera a faixa de peso da empresa, os tetos, a entrada mínima e os dados de preço quando cadastrados. A ordem considera a margem dos grupos, as prioridades habilitadas, a faixa de compra e o déficit da empresa. Os pesos finais usam apenas os valores efetivamente distribuídos.
- Um plano pode deixar saldo quando as regras impedem uma compra ou o orçamento é insuficiente. A redistribuição usa um número limitado de passagens e pode deixar saldo mesmo se outra combinação atender a mais metas. Compare o desvio projetado junto com o valor investido. Cada desvio agregado soma as diferenças absolutas entre peso e meta em pontos percentuais. Os pesos projetados assumem preços e câmbio constantes e os valores sugeridos são orçamentos, sem arredondamento para lotes ou estimativa de taxas.
- Para avaliar com aportes reais, salve o cenário antes da execução e vincule as compras do período. Compare os valores planejados e realizados nas linhas do plano. A comparação salva mostra as projeções que estavam disponíveis naquela data. As operações antigas anteriores à configuração ficam sem projeção histórica correspondente.

## Fontes para uma futura integração de fundamentos

- **Brasil.** Usar ITR e DFP da CVM para demonstrações trimestrais e anuais. Para reproduzir uma data histórica, guardar a identificação do emissor, a versão, o período contábil e quando cada entrega ou reapresentação ficou disponível. Se só houver data sem hora, considerar o dado disponível na sessão seguinte. [CVM — ITR](https://dados.cvm.gov.br/dataset/cia_aberta-doc-itr) · [CVM — DFP](https://dados.cvm.gov.br/dataset/cia_aberta-doc-dfp)
- **EUA.** Usar o histórico público de entregas do EDGAR para identificar a publicação e o Company Facts para obter os dados XBRL. Vincular cada fato ao identificador da entrega e usar somente a versão disponível na data de referência. [SEC — APIs públicas do EDGAR](https://www.sec.gov/search-filings/edgar-application-programming-interfaces)
- **Critério de implantação.** Começar com empresas de um mesmo tipo de negócio e conferir manualmente algumas métricas contra os demonstrativos. Antes de comparar resultados históricos, guardar também as cotações, a taxa de câmbio, o universo de candidatas e as revisões da estratégia que existiam em cada data. Separar as métricas por tipo de negócio e identificar os casos sem cobertura.

## Pesos iniciais para testar

Os pesos atuais usam a posição de 19/11/2026, com **R$ 20.988,61** em ações. Os alvos abaixo somam **50% Brasil e 50% EUA**, respeitando as metas setoriais normalizadas. São valores de referência para preenchimento manual. As duas posições financeiras novas são espaços para candidatas a pesquisar e aprovar.

| Setor e alvo | Ticker | Peso atual | Alvo sugerido |
| --- | --- | ---: | ---: |
| Financeiro · 25% | ITUB4 | 13,09% | 10,00% |
| | Candidata Financeiro BR | — | 6,00% |
| | V | 1,41% | 5,00% |
| | Candidata Financeiro US | — | 4,00% |
| Tecnologia · 25% | MSFT | 6,73% | 8,00% |
| | TOTS3 | 5,58% | 5,00% |
| | NVDA | 3,69% | 5,00% |
| | CSCO | 4,91% | 4,00% |
| | AMD | 3,98% | 3,00% |
| Saúde · 12,50% | JNJ | 12,21% | 5,00% |
| | ABBV | 9,93% | 4,50% |
| | RADL3 | 1,17% | 3,00% |
| Consumo · 12,50% | ABEV3 | 3,26% | 5,00% |
| | KO | 9,86% | 5,00% |
| | AMZN | 1,95% | 2,50% |
| Energia · 12,50% | PETR4 | 6,16% | 5,00% |
| | TAEE11 | 5,19% | 4,50% |
| | XOM | 0,57% | 3,00% |
| Materiais básicos · 6,25% | VALE3 | 5,32% | 5,25% |
| | LIN | 0,44% | 1,00% |
| Saneamento · 6,25% | SBSP3 | 4,55% | 6,25% |

Para o primeiro teste, use como referência **teto de 12%** e **tolerância de 1 p.p.** por empresa. Cadastre os parâmetros por empresa. Antes de escolher as duas candidatas, é possível salvar apenas os ativos existentes, cujos alvos somam 90%. O primeiro cenário compara quanto uma candidata em Financeiro BR reduz os desvios de Brasil e do setor sem aumentar a posição em Itaú.

### Faixas iniciais de compra para Ambev e Vale

Use os valores abaixo como parâmetros de teste da estratégia. As faixas de preço são operacionais e partem dos fechamentos de 30/11/2026. A faixa de peso aplica a tolerância de 1 p.p. aos alvos acima.

| Ativo | Faixa de peso nas ações | Preço mínimo | Preço máximo | Fechamento de 30/11/2026 |
| --- | ---: | ---: | ---: | ---: |
| Ambev (ABEV3) | 4,00% a 6,00% | R$ 14,75 | R$ 16,00 | R$ 16,02 |
| Vale (VALE3) | 4,25% a 6,25% | R$ 49,00 | R$ 55,00 | R$ 57,60 |

- **ABEV3.** O teto fica próximo do fechamento de referência. No 3T26, a Ambev registrou crescimento orgânico de volume e EBITDA normalizado. Na fotografia usada neste plano, o peso de 3,26% também estava abaixo da faixa de peso. [Cotação histórica](https://pt.investing.com/equities/ambev-pn-historical-data) · [Resultado do 3T26](https://www.sec.gov/Archives/edgar/data/1565025/000129281426005034/abevpr3q26_6k.htm)
- **VALE3.** O teto fica cerca de 4,5% abaixo do fechamento de referência. A margem adicional reflete a exposição ao minério de ferro. No 3T26, o EBITDA proforma caiu 20% em relação ao ano anterior, principalmente pela redução dos preços realizados do minério e por pressões de custos. O peso de 5,32% na fotografia já estava dentro da faixa. [Cotação histórica](https://www.cotab3.com.br/cotacoes?ticker=VALE3) · [Resultado do 3T26](https://www.vale.com/pt/confira-os-resultados-financeiros-do-3t26/-/categories)

Com aquele fechamento, os dois papéis ficariam acima do preço máximo no simulador. Use uma cotação recente ao simular. Preços abaixo do mínimo também pedem revisão.
