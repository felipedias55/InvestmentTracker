import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { By } from '@angular/platform-browser';
import { AssetPlanningEditor } from './asset-planning-editor';
import { Position } from '../portfolio/portfolio.service';
import { StrategyEditor, strategyModels } from './strategy-editor';

describe('StrategyEditor', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [StrategyEditor], providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());
  function create() {
    const f = TestBed.createComponent(StrategyEditor);
    f.componentRef.setInput('portfolioId', 1); f.componentRef.setInput('currency', 'BRL'); f.detectChanges();
    http.expectOne('/api/portfolios/1/strategies').flush([]); f.detectChanges(); return f;
  }
  it('saves company weights and an approved candidate in the strategy revision', () => {
    const f = create(), c = f.componentInstance;
    c.enabled.set(true);
    c.open.set(true);
    f.detectChanges();

    c.excludeRealEstateFromRemainder.set(true);
    c.companyRules.set([{ assetIds: [1, 2], targetPercentage: '10', tolerance: '1', maximumPercentage: '12' }]);
    c.watchlist.set([{ assetId: 3, approved: true, minimumEntryAmount: '1.000,25' }]);
    expect(c.valid()).toBe(true);
    c.save();

    const request = http.expectOne('/api/portfolios/1/strategies');
    expect(request.request.body.config.companyRules).toEqual([{ assetIds: [1, 2], targetPercentage: '10', tolerance: '1', maximumPercentage: '12' }]);
    expect(request.request.body.config.watchlist).toEqual([{ assetId: 3, approved: true, minimumEntryAmount: '1000.25' }]);
    expect(request.request.body.config.excludeRealEstateFromRemainder).toBe(true);
    request.flush({ profileId: request.request.body.profileId, revision: 1, config: request.request.body.config });
    expect(c.watchlist()[0].minimumEntryAmount).toBe('1.000,25');
    c.companyRules.set([{ assetIds: [1], targetPercentage: '13', tolerance: '1', maximumPercentage: '12' }]);
    expect(c.valid()).toBe(false);
    c.preset('custom');
    expect(c.config().watchlist).toEqual([]);
    expect(c.config().excludeRealEstateFromRemainder).toBe(false);
  });
  it('shows the combined weight of company tickers and offers unowned general assets as candidates', () => {
    const f = create(), c = f.componentInstance;
    const position = (assetId: number, baseCurrentValue: string, instrumentClass = 'general') =>
      ({ assetId, quantity: '1', baseCurrentValue, instrumentClass } as Position);
    f.componentRef.setInput('positions', [position(1, '200'), position(2, '100'), position(3, '700'), position(4, '500', 'reit')]);
    c.enabled.set(true);
    c.open.set(true);
    f.detectChanges();
    const editor = f.debugElement.query(By.directive(AssetPlanningEditor)).componentInstance as AssetPlanningEditor;
    editor.loadCatalog(true);
    http.expectOne('/api/assets').flush([1, 2, 3, 4, 5].map(id => ({ id, ticker: 'TEST' + id, assetTypeId: id === 4 ? 2 : 1 })));
    http.expectOne('/api/asset-types').flush([{ id: 1, instrumentClass: 'general' }, { id: 2, instrumentClass: 'reit' }]);
    http.expectOne('/api/currencies').flush([{ id: 1, code: 'BRL' }]);
    expect(editor.currentWeight([1, 2])).toBe('30,00%');
    expect(editor.watchlistChoices().map(asset => asset.id)).toEqual([5]);
    editor.addRule(1);
    f.detectChanges();
    editor.link(editor.companyRules()[0], 2);
    editor.addEntry(5);
    expect(c.companyRules()[0].assetIds).toEqual([1, 2]);
    expect(c.watchlist()[0]).toEqual({ assetId: 5, approved: false, minimumEntryAmount: '' });
  });
  it('saves specific bands as decimal fractions and keeps explicit zero distinct from blank', () => {
    const c = create().componentInstance; c.enabled.set(true); c.preset('bands');
    c.band('category', 1, '3,25'); c.band('sector', 2, '0'); c.bandQuery.set('outro filtro'); c.bandPage.set(9);
    expect(c.valid()).toBe(true); expect(c.config().bands).toEqual([{ dimension: 'category', groupId: 1, tolerance: '0.0325' }, { dimension: 'sector', groupId: 2, tolerance: '0.0000' }]);
    c.save(); const request = http.expectOne('/api/portfolios/1/strategies'); request.flush({ profileId: request.request.body.profileId, revision: 1, config: c.config() });
    expect(c.bands()['category:1']).toBe('3,25'); expect(c.bands()['sector:2']).toBe('0,00');
    c.band('sector', 2, ''); expect(c.config().bands).toHaveLength(1); c.preset('custom'); expect(c.config().bands).toEqual([]);
  });
  it('validates all stored bands and restores legacy strategies without inventing overrides', () => {
    const f = create(), c = f.componentInstance;
    for (const value of ['-1', '100,01', '1,001', 'texto']) { c.band('category', 1, value); expect(c.valid()).toBe(false); }
    c.bands.set(Object.fromEntries(Array.from({ length: 201 }, (_, i) => ['category:' + (i + 1), '1']))); expect(c.valid()).toBe(false);
    c.saved.set([{ profileId: 'old', revision: 1, config: { name: 'Antiga', model: 'bands', remainder: 'targets', rules: [], excludedCategoryIds: [], tolerance: '0.05' } }]);
    c.choose('old'); expect(c.config().bands).toEqual([]); expect(c.valid()).toBe(true);
    c.open.set(true); f.detectChanges(); expect(f.nativeElement.querySelector('select[aria-label="Modelo"]').value).toBe('bands');
    c.band('category', 999, '0'); expect(c.bandGroups().find(g => g.groupId === 999)?.name).toContain('indisponível');
  });
  it('includes buy and hold and requires explicit fixed real estate categories', () => {
    const f = create(), c = f.componentInstance;
    expect(strategyModels.some(m => m.id === 'buy-hold')).toBe(true);
    c.enabled.set(true); c.preset('real-estate');
    expect(c.valid()).toBe(false);
    c.rule(1, 'fixed', '500,00'); c.exclude(1,true);
    expect(c.valid()).toBe(true);
    expect(c.config().rules[0].value).toBe('500.00');
    c.rule(2, 'percent', '101');
    expect(c.valid()).toBe(false);
    c.rule(2, '', '');
    c.save();
    const request = http.expectOne('/api/portfolios/1/strategies');
    expect(request.request.body.config.excludedCategoryIds).toEqual([1]);
    request.flush({ profileId: request.request.body.profileId, revision: 1, config: c.config() });
    expect(c.revision()).toBe(1);
    http.expectNone(r => r.url.includes('/trades') || r.url.includes('/movements'));
  });
  it('restores percentages without floating point artifacts and starts a new profile for another model', () => {
    const c = create().componentInstance;
    c.saved.set([{ profileId: 'test', revision: 2, config: { name: 'Faixas', model: 'bands', remainder: 'targets', excludedCategoryIds: [], rules: [], tolerance: '0.07' } }]);
    c.choose('test');
    expect(c.tolerance()).toBe('7,00');
    expect(c.config().tolerance).toBe('0.0700');
    expect(c.valid()).toBe(true);
    c.preset('buy-hold');
    expect(c.profileId()).toBe('');
    expect(c.remainder()).toBe('targets');
  });
  it('validates the fixed-amount boundary without rounding decimal strings', () => {
    const c = create().componentInstance;
    c.rule(1, 'fixed', '999.999.999.999.999,99');
    expect(c.valid()).toBe(true);
    expect(c.config().rules[0].value).toBe('999999999999999.99');
    c.rule(1, 'fixed', '1.000.000.000.000.000');
    expect(c.valid()).toBe(false);
    c.rule(1, 'fixed', '999.999.999.999.999,999');
    expect(c.valid()).toBe(false);
    c.rule(1, 'percent', '100,01');
    expect(c.valid()).toBe(false);
  });
  it('retains all rules and exclusions when filtering or paging the editor', () => {
    const f = create(), c = f.componentInstance;
    f.componentRef.setInput('categories', Array.from({length:12}, (_, i) => ({groupId:i+1,name:'Grupo '+i,currentValue:'0',currentPercentage:'0',targetPercentage:'0',difference:'0'})));
    c.enabled.set(true); c.rule(1, 'fixed', '20,50'); c.rule(12, 'percent', '10'); c.exclude(1,true);
    c.pageIndex.set(1); f.detectChanges(); expect(c.pageCategories()).toHaveLength(2);
    c.query.set('Grupo 11'); expect(c.pageCategories()).toHaveLength(1);
    expect(c.config().rules).toEqual([{categoryId:1,kind:'fixed',value:'20.50',priority:100},{categoryId:12,kind:'percent',value:'10',priority:100}]);
    expect(c.config().excludedCategoryIds).toEqual([1]);
    c.open.set(true); f.detectChanges(); c.open.set(false); f.detectChanges();
    expect(c.config().rules).toHaveLength(2); http.expectNone(r => r.method === 'POST');
  });
  it('persists blocked pairs independently from category exclusions and restores legacy profiles', () => {
    const f = create(), c = f.componentInstance;
    c.enabled.set(true); c.block({ categoryId: 1, sectorId: 2 }, true); c.exclude(1, true);
    c.combinationQuery.set('inexistente'); c.combinationPage.set(10);
    expect(c.config().excludedCombinations).toEqual([{ categoryId: 1, sectorId: 2 }]);
    expect(c.config().excludedCategoryIds).toEqual([1]);
    c.save(); const request = http.expectOne('/api/portfolios/1/strategies');
    expect(request.request.body.config.excludedCombinations).toEqual([{ categoryId: 1, sectorId: 2 }]);
    request.flush({ profileId: request.request.body.profileId, revision: 1, config: c.config() });
    expect(c.isBlocked({ categoryId: 1, sectorId: 2 })).toBe(true);
    c.preset('custom'); expect(c.blockedCombinations()).toEqual([]);
    c.saved.set([{ profileId: 'legacy', revision: 1, config: { name: 'Antiga', model: 'regular', remainder: 'equal', rules: [], excludedCategoryIds: [], tolerance: '0' } }]);
    c.choose('legacy'); expect(c.blockedCombinations()).toEqual([]);
  });
  it('keeps a saved unavailable pair visible so it can be removed', () => {
    const c = create().componentInstance;
    c.block({ categoryId: 999, sectorId: 777 }, true);
    expect(c.combinations()[0].category).toContain('indisponível #999');
    c.block({ categoryId: 999, sectorId: 777 }, false);
    expect(c.config().excludedCombinations).toEqual([]);
  });
  it('saves and restores decimal caps independently of filters and treats a blank as no limit', () => {
    const c = create().componentInstance; c.enabled.set(true);
    c.limit('category', 1, '33,33'); c.limit('sector', 2, '0'); c.limitQuery.set('não corresponde'); c.limitPage.set(8);
    expect(c.valid()).toBe(true);
    expect(c.config().concentrationLimits).toEqual([{ dimension: 'category', groupId: 1, maximumPercentage: '33.33' }, { dimension: 'sector', groupId: 2, maximumPercentage: '0' }]);
    c.save(); const request = http.expectOne('/api/portfolios/1/strategies');
    request.flush({ profileId: request.request.body.profileId, revision: 1, config: c.config() });
    expect(c.limits()['category:1']).toBe('33,33'); expect(c.limits()['sector:2']).toBe('0');
    c.limit('sector', 2, ''); expect(c.config().concentrationLimits).toHaveLength(1);
    c.preset('custom'); expect(c.config().concentrationLimits).toEqual([]);
  });
  it('rejects invalid caps and preserves old profiles without adding a limit', () => {
    const c = create().componentInstance;
    for (const value of ['-1', '100,01', '10,001', 'texto']) { c.limit('category', 1, value); expect(c.valid()).toBe(false); }
    c.saved.set([{ profileId: 'old', revision: 1, config: { name: 'Antiga', model: 'regular', remainder: 'equal', rules: [], excludedCategoryIds: [], tolerance: '0' } }]);
    c.choose('old'); expect(c.valid()).toBe(true); expect(c.config().concentrationLimits).toEqual([]);
  });
  it('persists rule/group priorities and currency preferences without dropping them during search', () => {
    const c = create().componentInstance; c.enabled.set(true); c.usePriorities.set(true);
    c.rule(1, 'fixed', '100'); c.rulePriority(1, '2');
    c.prefer({ categoryId: 1, sectorId: 3 }, 'priority', '1'); c.prefer({ categoryId: 1, sectorId: 3 }, 'currency', 'USD');
    c.combinationQuery.set('outro filtro');
    expect(c.config().rules[0].priority).toBe(2);
    expect(c.config().groupPreferences).toEqual([{ categoryId: 1, sectorId: 3, priority: 1, preferredCurrency: 'USD' }]);
    c.save(); const request = http.expectOne('/api/portfolios/1/strategies');
    request.flush({ profileId: request.request.body.profileId, revision: 1, config: c.config() });
    expect(c.usePriorities()).toBe(true); expect(c.preference({ categoryId: 1, sectorId: 3 }).currency).toBe('USD');
    c.preset('custom'); expect(c.usePriorities()).toBe(false); expect(c.config().groupPreferences).toEqual([]);
  });
  it('rejects fractional priorities and restores the default for old configurations', () => {
    const c = create().componentInstance;
    c.rule(1, 'fixed', '10'); c.rulePriority(1, '1,5'); expect(c.valid()).toBe(false);
    c.saved.set([{ profileId: 'old', revision: 1, config: { name: 'Old', model: 'custom', remainder: 'equal', rules: [], excludedCategoryIds: [], tolerance: '0' } }]);
    c.choose('old'); expect(c.valid()).toBe(true); expect(c.usePriorities()).toBe(false); expect(c.config().groupPreferences).toEqual([]);
  });

});
