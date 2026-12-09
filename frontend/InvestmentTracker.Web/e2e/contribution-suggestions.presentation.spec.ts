import { test, expect } from '@playwright/test';
import { testDashboard, testPortfolio } from '../src/app/features/allocation/allocation.test-data';

test('sugestões de ativos destacam valores e comparativos preservam moeda e privacidade', async ({ page }, info) => {
  const errors: string[] = [];
  const writes: string[] = [];
  page.on('pageerror', error => errors.push(error.message));
  const basePosition = { quantity: '10', investedAmount: '1000', currentValue: '1200', income: '45', currencyCode: 'BRL', instrumentClass: 'general', updatedOn: '2026-12-04', assetCategoryId: 1, assetCategoryName: 'Ações', sectorName: 'Tecnologia', exchangeRate: '1', isStale: false, isFallback: false, pricePerformance: { averagePrice: '100', unitPrice: '120', variation: '0.2' }, returnPerformance: { incomeRatio: '0.045', combinedRatio: '0.245' } };
  const positions = [
    { ...basePosition, id: 11, assetId: 1, ticker: 'ACAO3', name: 'Empresa de exemplo' },
    { ...basePosition, id: 12, assetId: 2, ticker: 'FUNDO11', name: 'Fundo imobiliário', instrumentClass: 'fii', assetCategoryId: 2, assetCategoryName: 'FIIs', income: '80', returnPerformance: { incomeRatio: '0.08', combinedRatio: '0.28' } },
    { ...basePosition, id: 13, assetId: 3, ticker: 'REIT', name: 'Imobiliário americano', instrumentClass: 'reit', assetCategoryId: 3, assetCategoryName: 'REITs', currencyCode: 'USD', quantity: '2', investedAmount: '200', currentValue: '240', income: '20', returnPerformance: { incomeRatio: '0.1', combinedRatio: '0.3' } },
    { ...basePosition, id: 14, assetId: 4, ticker: 'BAIXA3', name: 'Empresa com desvalorização', currentValue: '900', income: '150', pricePerformance: { averagePrice: '100', unitPrice: '90', variation: '-0.1' }, returnPerformance: { incomeRatio: '0.15', combinedRatio: '0.05' } },
    { ...basePosition, id: 15, assetId: 5, ticker: 'MAIOR3', name: 'Empresa com maior valorização', currentValue: '1500', income: '10', pricePerformance: { averagePrice: '100', unitPrice: '150', variation: '0.5' }, returnPerformance: { incomeRatio: '0.01', combinedRatio: '0.51' } },
    { ...basePosition, id: 16, assetId: 6, ticker: 'RENDA11', name: 'Fundo com mais proventos brutos', instrumentClass: 'fii', assetCategoryId: 2, assetCategoryName: 'FIIs', quantity: '100', investedAmount: '10000', currentValue: '11000', income: '400', pricePerformance: { averagePrice: '100', unitPrice: '110', variation: '0.1' }, returnPerformance: { incomeRatio: '0.04', combinedRatio: '0.14' } },
    { ...basePosition, id: 17, assetId: 7, ticker: 'COTA11', name: 'Fundo sem valorização', instrumentClass: 'fii', assetCategoryId: 2, assetCategoryName: 'FIIs', currentValue: '1000', income: '30', pricePerformance: { averagePrice: '100', unitPrice: '100', variation: '0' }, returnPerformance: { incomeRatio: '0.03', combinedRatio: '0.03' } },
    { ...basePosition, id: 18, assetId: 8, ticker: 'SEMPRECO3', name: 'Empresa sem cotação', income: '0', pricePerformance: null, returnPerformance: null }
  ];
  const dashboard = { ...testDashboard, summary: { ...testDashboard.summary, positions }, allocation: { ...testDashboard.allocation, sectorTargetsConfigured: true } };
  const asset = { assetId: 1, ticker: 'ACAO3', currency: 'BRL', isNew: false, decision: 'reinforce', reason: 'Empresa e categoria abaixo da meta, dentro da faixa de compra.', amount: '1000', currencyAmount: '1000', staleRate: false, priceStatus: null, currentCompanyWeight: 0.1, projectedCompanyWeight: 0.15, targetCompanyWeight: 0.2, maximumCompanyWeight: 0.25 };
  const comparison = { budget: '1500', reserved: '0', unallocatedReserve: '0', referenceDate: '2026-12-04', scenarios: [
    { mode: 'groups', allocated: '1500', unallocated: '0', groups: [], assets: [] },
    { mode: 'holdings', allocated: '1000', unallocated: '500', groups: [], assets: [asset, { ...asset, assetId: 2, ticker: 'FUNDO11', amount: '0', decision: 'hold', reason: 'Sem aporte: limite de concentração atingido.' }] },
    { mode: 'watchlist', allocated: '1500', unallocated: '0', groups: [], assets: [asset, { ...asset, assetId: 4, ticker: 'NOVA3', amount: '500', isNew: true, decision: 'start' }] }
  ] };
  await page.route('**/api/**', async route => {
    const path = new URL(route.request().url()).pathname;
    if (route.request().method() !== 'GET') writes.push(path);
    const responses: Record<string, unknown> = {
      '/api/portfolios': [testPortfolio], '/api/portfolios/1/dashboard': dashboard,
      '/api/portfolios/1/strategies': [],
      '/api/portfolios/1/contribution-plan': { dashboard, category: null, sector: null, plan: { unallocated: '0', rows: [] }, assetComparison: comparison },
      '/api/portfolios/1/history': { portfolio: testPortfolio, today: '2026-12-04', months: [], years: [], cashFlows: [] },
      '/api/portfolios/1/income/analysis': { months: [], years: [], assets: [], convertedMonths: [], convertedYears: [] }
    };
    if (!(path in responses)) throw new Error('Unexpected API call: ' + path);
    await route.fulfill({ json: responses[path] });
  });
  await page.goto('/contributions');
  await page.locator('#contribution-amount').fill('1.500,00');
  await page.getByRole('button', { name: 'Simular aporte', exact: true }).click();
  const report = page.locator('app-asset-contribution-report');
  await expect(report.getByRole('heading', { name: 'Sugestões de ativos para o aporte' })).toBeVisible();
  await expect(report.locator('.headline')).toContainText('BRL 1.000,00');
  await expect(report.getByRole('link', { name: 'Registrar compra de ACAO3' })).toHaveAttribute('href', '/trades?portfolioId=1&assetId=1&kind=buy');
  await expect(report.locator('.scenario-total')).toContainText('BRL 500,00');
  const diagnostic = page.locator('details').filter({ has: page.locator('#simulation-diagnostics') });
  await expect(diagnostic).not.toHaveAttribute('open', '');
  await expect(report.getByText('Sem aporte: limite de concentração atingido.')).toBeHidden();
  await report.getByText('Ativos sem aporte sugerido (1)', { exact: true }).click();
  await expect(report.getByText('Sem aporte: limite de concentração atingido.')).toBeVisible();
  await report.locator('mat-button-toggle').filter({ hasText: 'Com candidatas' }).click();
  await expect(report.locator('.headline')).toHaveCount(2);
  await report.getByRole('link', { name: 'Registrar compra de NOVA3' }).scrollIntoViewIfNeeded();
  await page.screenshot({ path: info.outputPath('asset-suggestions.png'), fullPage: false });

  const charts = page.locator('app-position-performance');
  await expect(charts.getByRole('combobox', { name: 'Moeda do comparativo' })).toHaveValue('');
  await expect(charts.getByRole('combobox', { name: 'Ordenar posições por' })).toHaveValue('combined');
  const preview = charts.locator('> section .position-comparison');
  await expect(preview.locator('article')).toHaveCount(5);
  await expect(preview.locator('article').first()).toHaveAttribute('data-position-id', '15');
  await expect(preview.locator('article').nth(1)).toHaveAttribute('data-position-id', '13');
  await expect(preview.locator('[data-position-id="13"]')).toContainText('USD 200,00');
  await expect(preview.locator('[data-position-id="15"]')).toContainText('BRL 1.000,00');
  await expect(preview.locator('.price-comparison')).toHaveCount(5);
  await expect(preview.locator('.income-comparison')).toHaveCount(5);
  await expect(charts.getByText('BRL 80,00', { exact: true })).toBeVisible();
  const more = charts.getByRole('button', { name: 'Ver mais', exact: true });
  await more.click();
  const modal = page.getByRole('dialog', { name: 'Preço e proventos · todas as posições', exact: true });
  await expect(modal.locator('article')).toHaveCount(8);
  await expect(modal.getByRole('combobox', { name: 'Moeda do comparativo' })).toHaveValue('');
  await modal.getByRole('combobox', { name: 'Moeda do comparativo' }).selectOption('BRL');
  await expect(modal.locator('article')).toHaveCount(7);
  await modal.getByRole('combobox', { name: 'Moeda do comparativo' }).selectOption('');
  await expect(modal.locator('article')).toHaveCount(8);
  const columns = await modal.locator('article').first().evaluate(row => {
    const price = row.querySelector('.price-comparison')!.getBoundingClientRect();
    const income = row.querySelector('.income-comparison')!.getBoundingClientRect();
    return { priceLeft: price.left, priceTop: price.top, priceBottom: price.bottom, incomeLeft: income.left, incomeTop: income.top };
  });
  if (info.project.name.startsWith('desktop')) {
    expect(columns.priceLeft).toBeLessThan(columns.incomeLeft);
    expect(columns.priceTop).toBe(columns.incomeTop);
  } else expect(columns.incomeTop).toBeGreaterThanOrEqual(columns.priceBottom);
  await modal.getByRole('combobox', { name: 'Ordenar posições por' }).selectOption('income');
  await expect(modal.locator('article').first()).toHaveAttribute('data-position-id', '14');
  await expect(modal.locator('article').first().locator('.income-comparison')).toContainText('15,00%');
  await modal.getByRole('combobox', { name: 'Ordenar posições por' }).selectOption('combined');
  await expect(modal.locator('article').first()).toHaveAttribute('data-position-id', '15');
  await expect(modal.locator('article').first()).toContainText('Ganho combinado: 51,00%');
  await modal.getByRole('combobox', { name: 'Ordenar posições por' }).selectOption('income');
  await modal.getByRole('combobox', { name: 'Categoria do comparativo' }).selectOption('id:2');
  await expect(modal.locator('article')).toHaveCount(3);
  await expect(modal.locator('article').first()).toHaveAttribute('data-position-id', '12');
  const labels = modal.locator('article').first().locator('.income-comparison .series span');
  await expect(labels).toHaveText(['Total investido', 'Proventos acumulados']);
  await modal.screenshot({ path: info.outputPath('performance-modal.png'), animations: 'disabled' });
  await modal.getByRole('combobox', { name: 'Moeda do comparativo' }).selectOption('USD');
  await expect(modal.locator('article')).toHaveCount(0);
  await expect(modal).toContainText('Nenhuma posição');
  await page.keyboard.press('Escape');
  await expect(more).toBeFocused();
  await more.click();
  await expect(modal.locator('article')).toHaveCount(0);
  await modal.getByRole('combobox', { name: 'Categoria do comparativo' }).selectOption('id:3');
  await expect(modal.locator('article')).toHaveCount(1);
  await expect(modal.locator('.price-comparison')).toContainText('USD 120,00');
  await expect(modal.locator('.income-comparison')).toContainText('USD 20,00');
  await expect(modal.locator('.income-comparison')).toContainText('10,00%');
  expect(await modal.evaluate(element => element.scrollWidth <= element.clientWidth)).toBe(true);
  await page.keyboard.press('Escape');
  await expect(modal).toHaveCount(0);
  await expect(more).toBeFocused();
  await charts.getByRole('combobox', { name: 'Moeda do comparativo' }).selectOption('USD');
  await expect(charts.getByText('USD 20,00', { exact: true })).toBeVisible();
  await expect(charts).not.toContainText('FUNDO11');
  await page.getByRole('button', { name: 'Ocultar valores', exact: true }).click();
  await expect(charts).not.toContainText('200,00');
  for (const bar of await charts.locator('.track span').all()) await expect(bar).toHaveCSS('width', '0px');
  await more.click();
  await expect(modal).not.toContainText('20,00');
  await modal.getByRole('combobox', { name: 'Ordenar posições por' }).selectOption('combined');
  await expect(modal).not.toContainText('30,00%');
  await expect(modal).not.toContainText('10,00%');
  for (const bar of await modal.locator('.track span').all()) await expect(bar).toHaveCSS('width', '0px');
  await modal.getByRole('button', { name: 'Fechar detalhes', exact: true }).click();
  await expect(more).toBeFocused();
  await page.getByRole('button', { name: 'Mostrar valores', exact: true }).click();
  await charts.screenshot({ path: info.outputPath('simulator-performance.png') });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);

  await page.goto('/dashboard');
  const card = page.locator('[data-chart-id="performance"]');
  await expect(card.getByRole('combobox', { name: 'Moeda do comparativo' })).toHaveValue('');
  await expect(card.getByRole('combobox', { name: 'Ordenar posições por' })).toHaveValue('combined');
  await expect(card).toContainText('20,00%');
  await card.screenshot({ path: info.outputPath('dashboard-performance.png') });
  await card.getByRole('button', { name: 'Ver mais', exact: true }).click();
  await expect(modal.locator('article')).toHaveCount(8);
  await modal.getByRole('combobox', { name: 'Categoria do comparativo' }).selectOption('id:1');
  await expect(modal.locator('article')).toHaveCount(4);
  await page.keyboard.press('Escape');
  await card.getByRole('button', { name: 'Recolher', exact: true }).click();
  await page.reload();
  await expect(page.locator('#chart-performance')).toBeHidden();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  expect(writes).toEqual(['/api/portfolios/1/contribution-plan']);
  expect(errors).toEqual([]);
});
