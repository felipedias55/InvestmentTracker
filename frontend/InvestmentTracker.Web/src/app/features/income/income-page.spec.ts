import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { AssetSelector } from '../../shared/asset-selector';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { brazilianLocaleProvider } from '../../core/locale';
import { IncomePage } from './income-page';
import { testDashboard, testPortfolio } from '../allocation/allocation.test-data';

const asset = { id: 10, ticker: 'TEST', name: 'Teste', currencyId: 1, assetTypeId: 1, countryId: 1, assetCategoryId: 1, sectorId: 1, createdAt: '' };
const trade = { id: 1, date: '2026-09-08', kind: 'buy', ticker: 'TEST', currencyCode: 'BRL', quantity: '2', unitPrice: '10.1234', amount: '20.2468', cashAssetName: null };
describe('IncomePage', () => {
  let http: HttpTestingController;
  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [IncomePage], providers: [brazilianLocaleProvider,
      provideRouter([]), provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());
  function flush(portfolio = 1, trades: unknown[] = []) {
    http.expectOne(`/api/portfolios/${portfolio}`).flush(testDashboard.summary);
    http.expectOne('/api/assets').flush([asset]);
    http.expectOne('/api/currencies').flush([{ id: 1, code: 'BRL', name: 'Real' }]);
    http.expectOne(`/api/portfolios/${portfolio}/external-assets`).flush({ ...testDashboard.externalAssets,
      items: [{ id: 5, name: 'Saldo', currencyId: 1, currencyCode: 'BRL', value: '1000' }] });
    http.expectOne(r => r.url === `/api/portfolios/${portfolio}/income/page`).flush({ items: trades, total: trades.length, pageIndex: 0, pageSize: 10 });
    http.expectOne(`/api/portfolios/${portfolio}/income/analysis`).flush({ months: [], years: [], assets: [] });
  }
  function initialize() {
    const fixture = TestBed.createComponent(IncomePage); fixture.detectChanges();
    http.expectOne('/api/portfolios').flush([testPortfolio]); flush(); fixture.detectChanges(); return fixture;
  }
  it('keeps zero positions eligible and preserves the receipt draft until a different asset is chosen', () => {
    const f = initialize(), c = f.componentInstance;
    const position = { id: 90, assetId: 10, ticker: 'TEST', name: 'Teste', currencyCode: 'BRL', quantity: '0', investedAmount: '0', currentValue: '0', income: '0', baseInvestedAmount: '0', baseCurrentValue: '0', baseIncome: '0', exchangeRate: null, rateDate: null, isStale: false, isFallback: false };
    c.summary.set({ ...testDashboard.summary, positions: [{ ...position, id: 90, assetId: 10, quantity: '0' }, { ...position, id: 91, assetId: 11 }] });
    c.openReceipt(); c.form.patchValue({ assetId: 10, amount: '12,50', cashAssetId: 5, baseAmount: '10' }); f.detectChanges();
    const selector = f.debugElement.query(By.directive(AssetSelector)).componentInstance as AssetSelector;
    expect(c.receiptChoices().map(p => p.id)).toEqual([10, 11]);
    selector.toggle(); selector.query.set('inexistente'); selector.close(); selector.choose(10);
    expect(c.form.getRawValue()).toMatchObject({ assetId: 10, cashAssetId: 5, baseAmount: '10', amount: '12,50' });
    selector.choose(11); expect(c.form.getRawValue()).toMatchObject({ assetId: 11, cashAssetId: 0, baseAmount: '', amount: '12,50' });
  });
  it('aggregates chart periods per currency and keeps missing conversions pending', () => {
    const component = initialize().componentInstance;
    const row = { period: '2026-01', ticker: 'TEST', assetId: 1, currencyCode: 'BRL', received: '10', reversed: '0', net: '10' };
    component.analysis.set({ months: [row, { ...row, assetId: 2, ticker: 'OTHER', net: '-4' }, { ...row, currencyCode: 'USD', net: '20' }], years: [], assets: [] });
    expect(component.chartGroups().map(g => [g.currency, g.total])).toEqual([['BRL', 6], ['USD', 20]]);
    component.analysis.set({ months: [row, { ...row, assetId: 2, net: null }], years: [], assets: [] });
    expect(component.chartGroups()[0].total).toBeNull();
    expect(component.chartGroups()[0].points[0].value).toBeNull();
  });
  it('submits one operation with exact Brazilian decimals and refreshes the ledger', () => {
    const fixture = initialize(); const component = fixture.componentInstance;
    component.openReceipt(); component.form.patchValue({ assetId: 10, amount: '20,2468' });
    fixture.detectChanges(); fixture.nativeElement.querySelector('form:has(#income-date)').dispatchEvent(new Event('submit'));
    const request = http.expectOne('/api/portfolios/1/income');
    expect(request.request.method).toBe('POST');
    expect(request.request.body.amount).toBe('20.2468');
    expect(request.request.body.cashAssetId).toBeNull();
    component.save(); http.expectNone('/api/portfolios/1/income');
    request.flush(trade); flush(1, [trade]); fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('20,2468');
    expect(fixture.nativeElement.textContent).toContain('Fora dos saldos da carteira');
    expect(component.form.controls.amount.value).toBe('');
    http.expectNone('/api/portfolios/1/history/cash-flows');
  });
  it('keeps the request ID after a network failure to avoid repeating a purchase', () => {
    const fixture = initialize(); const component = fixture.componentInstance;
    component.form.patchValue({ assetId: 10, amount: '20' }); component.save();
    const first = http.expectOne('/api/portfolios/1/income'); const id = first.request.body.requestId;
    first.error(new ProgressEvent('error'));
    component.save(); const retry = http.expectOne('/api/portfolios/1/income');
    expect(retry.request.body.requestId).toBe(id);
    retry.flush(trade); flush(1, [trade]);
  });
  it('releases a stalled receipt after timeout and retries the same operation without losing its draft', () => {
    const component = initialize().componentInstance;
    vi.useFakeTimers();
    try {
      component.openReceipt(); component.form.patchValue({ assetId: 10, amount: '20' }); component.save();
      const pending = http.expectOne('/api/portfolios/1/income'); const requestId = pending.request.body.requestId;
      expect(component.saving()).toBe(true);
      vi.advanceTimersByTime(30_000);
      expect(pending.cancelled).toBe(true); expect(component.saving()).toBe(false);
      expect(component.formOpen()).toBe(true); expect(component.form.controls.amount.value).toBe('20');
      expect(component.error()).toContain('mesma solicitação');
      component.save(); const retry = http.expectOne('/api/portfolios/1/income');
      expect(retry.request.body.requestId).toBe(requestId);
      retry.flush(trade); flush(1, [trade]); expect(component.formOpen()).toBe(false);
    } finally { vi.useRealTimers(); }
  });
  it('credits the chosen balance and blocks nonpositive income', () => {
    const fixture = initialize(); const component = fixture.componentInstance;
    component.form.patchValue({ assetId: 10, amount: '0', cashAssetId: 5 });
    component.save(); http.expectNone('/api/portfolios/1/income');
    component.form.patchValue({ amount: '1' }); component.save();
    const request = http.expectOne('/api/portfolios/1/income');
    expect(request.request.body.cashAssetId).toBe(5);
    request.flush({ ...trade, cashAssetName: 'Saldo' }); flush();
  });
  it('filters monthly receipts by year, currency and asset without combining currencies', () => {
    const fixture = initialize(); const component = fixture.componentInstance;
    const brl = { period: '2026-09', ticker: 'TEST', assetId: 1, currencyCode: 'BRL', received: '10', reversed: '2', net: '8' };
    const usd = { ...brl, assetId: 2, ticker: 'OTHER', currencyCode: 'USD' };
    component.analysis.set({ months: [brl, usd, { ...brl, period: '2025-09' }], years: [], assets: [brl, usd] });
    component.analysisYear.set('2026'); component.analysisCurrency.set('BRL');
    expect(component.analysisRows()).toEqual([brl]);
    component.query.set('other'); expect(component.analysisRows()).toEqual([]);
    component.analysisCurrency.set('USD'); expect(component.analysisRows()).toEqual([usd]);
  });

  it('records the manual historical equivalent with exact Brazilian precision', () => {
    const fixture = initialize(); const component = fixture.componentInstance;
    component.assets.set([{ ...asset, currencyId: 2 }]);
    component.currencies.set([{ id: 1, code: 'BRL', name: 'Real' }, { id: 2, code: 'USD', name: 'Dólar' }]);
    component.form.patchValue({ assetId: 10, amount: '10', baseAmount: '51,2345' }); component.save();
    const request = http.expectOne('/api/portfolios/1/income'); expect(request.request.body.baseAmount).toBe('51.2345');
    request.flush(trade); flush();
  });
  it('preserves revision and request ID when supplementing a receipt after a network failure', () => {
    const fixture = initialize(); const component = fixture.componentInstance;
    component.openConversion({ id: 7, date: '2026-09-01', ticker: 'TEST', currencyCode: 'USD', amount: '10', cashAssetName: null, notes: null,
      conversions: [{ id: 1, revision: 2, baseCurrencyCode: 'BRL', baseAmount: '50', rate: '5', rateDate: '2026-09-01', source: 'manual', reason: 'Extrato', createdAtUtc: '' }] });
    component.conversionForm.patchValue({ baseAmount: '52,1234', reason: 'Retificação' }); component.saveConversion();
    const first = http.expectOne('/api/portfolios/1/income/7/conversions');
    expect(first.request.body.expectedRevision).toBe(2); expect(first.request.body.baseAmount).toBe('52.1234');
    const requestId = first.request.body.requestId; first.error(new ProgressEvent('error'));
    component.saveConversion(); const retry = http.expectOne('/api/portfolios/1/income/7/conversions');
    expect(retry.request.body.requestId).toBe(requestId); retry.flush({}); flush();
    expect(component.pendingConversion()).toBeNull();
  });
  it('shows pending converted totals instead of a misleading partial sum', () => {
    const fixture = initialize(); const component = fixture.componentInstance;
    component.analysis.set({ months: [], years: [], assets: [], baseCurrencyCode: 'BRL',
      convertedMonths: [{ period: '2026-09', ticker: 'TEST', assetId: 1, currencyCode: 'BRL', received: null, reversed: null, net: null, missingConversions: 1 }] });
    component.section.set('analysis'); component.valueMode.set('base'); fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Conversão pendente');
    expect(component.analysisRows()[0].net).toBeNull();
  });

  it('paginates pending receipts independently of analysis and cancels previous queries', () => {
    const c = initialize().componentInstance;
    const row = { period: '2026-01', ticker: 'TEST', assetId: 1, currencyCode: 'BRL', received: '10', reversed: '0', net: '10' };
    c.analysis.set({ months: [row], years: [], assets: [] });
    c.changePage({ pageIndex: 2, pageSize: 10 }); const old = http.expectOne(r => r.url.endsWith('/income/page'));
    c.filters.patchValue({ search: 'OTHER', pendingOnly: 'true' }); c.applyFilters();
    expect(old.cancelled).toBe(true);
    const page = http.expectOne(r => r.url.endsWith('/income/page'));
    expect(page.request.params.get('pendingOnly')).toBe('true'); expect(page.request.params.get('pageIndex')).toBe('0');
    page.flush({ items: [], total: 0, pageIndex: 0, pageSize: 10 });
    expect(c.chartGroups()[0].total).toBe(10);
    c.query.set('TEST'); expect(c.analysisRows()).toEqual([row]);
    c.filters.patchValue({ from: '2026-10-21', to: '2026-01-01' }); c.applyFilters();
    http.expectNone(r => r.url.endsWith('/income/page')); expect(c.listError()).toContain('data inicial');
  });

});
