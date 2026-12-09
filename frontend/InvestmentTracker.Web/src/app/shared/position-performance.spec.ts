import { TestBed } from '@angular/core/testing';
import { PositionPerformance } from './position-performance';
import { ValuePrivacy } from '../core/value-privacy';
import { brazilianLocaleProvider } from '../core/locale';

describe('PositionPerformance', () => {
  it('ranks all instrument classes together, limits the preview to five and filters before ranking', () => {
    TestBed.configureTestingModule({ imports: [PositionPerformance], providers: [brazilianLocaleProvider] });
    const fixture = TestBed.createComponent(PositionPerformance);
    const variations = [null, '-0.3', '0.1', '0', '0.5', '-0.1', '0.1'];
    fixture.componentRef.setInput('positions', ['general', 'fii'].flatMap((instrumentClass, group) => variations.map((variation, index) => ({
      id: group * 10 + index, assetId: group * 10 + index, ticker: `TEST${index}`, name: 'Exemplo',
      currencyCode: 'BRL', quantity: '1', instrumentClass, assetCategoryId: group + 1, assetCategoryName: group ? 'Fundos' : 'Ações', investedAmount: '100', income: String(index * 10),
      pricePerformance: { averagePrice: '100', unitPrice: null, variation },
      returnPerformance: { incomeRatio: String(index / 10), combinedRatio: variation == null ? null : (Number(variation) + index / 10).toFixed(2) }
    }))));
    fixture.detectChanges();
    const component = fixture.componentInstance;
    expect(component.order()).toBe('combined');
    expect(component.currency()).toBe('');
    expect(component.preview().map(p => p.id)).toEqual([4, 14, 6, 16, 5]);
    component.order.set('variation'); fixture.detectChanges();
    expect(component.preview().map(p => p.id)).toEqual([4, 14, 2, 12, 6]);
    expect(component.filtered()).toHaveLength(14);
    component.selectedCategory.set('id:2'); fixture.detectChanges();
    expect(component.preview().map(p => p.ticker)).toEqual(['TEST4', 'TEST2', 'TEST6', 'TEST3', 'TEST5']);
    expect(component.filtered().map(p => p.id)).toEqual([14, 12, 16, 13, 15, 11, 10]);
    component.order.set('income'); fixture.detectChanges();
    expect(component.preview().map(p => p.ticker)).toEqual(['TEST6', 'TEST5', 'TEST4', 'TEST3', 'TEST2']);
    expect(component.filtered().map(p => p.id)).toEqual([16, 15, 14, 13, 12, 11, 10]);
    component.order.set('combined'); fixture.detectChanges();
    expect(component.filtered().map(p => p.id)).toEqual([14, 16, 15, 12, 13, 11, 10]);
  });

  it('ranks by the supplied income and combined percentages instead of gross income and leaves missing returns last', () => {
    TestBed.configureTestingModule({ imports: [PositionPerformance], providers: [brazilianLocaleProvider] });
    const fixture = TestBed.createComponent(PositionPerformance);
    fixture.componentRef.setInput('positions', [
      { id: 1, assetId: 1, ticker: 'GROSS', name: 'Maior valor bruto', quantity: '1', currencyCode: 'BRL', investedAmount: '10000', income: '100', returnPerformance: { incomeRatio: '0.01', combinedRatio: '0.21' } },
      { id: 2, assetId: 2, ticker: 'INCOME', name: 'Maior percentual em proventos', quantity: '1', currencyCode: 'BRL', investedAmount: '100', income: '50', returnPerformance: { incomeRatio: '0.5', combinedRatio: '0.4' } },
      { id: 3, assetId: 3, ticker: 'FREE', name: 'Sem custo', quantity: '1', currencyCode: 'BRL', investedAmount: '0', income: '200', returnPerformance: { incomeRatio: null, combinedRatio: null } },
      { id: 4, assetId: 4, ticker: 'GAIN', name: 'Maior ganho combinado', quantity: '1', currencyCode: 'BRL', investedAmount: '100', income: '10', returnPerformance: { incomeRatio: '0.1', combinedRatio: '0.6' } }
    ]);
    const component = fixture.componentInstance;
    component.order.set('income'); fixture.detectChanges();
    expect(component.filtered().map(p => p.id)).toEqual([2, 4, 1, 3]);
    expect(fixture.nativeElement.querySelector('.income-comparison').textContent).toContain('Total investido');
    expect(fixture.nativeElement.querySelector('.income-comparison').textContent).toContain('Proventos acumulados');
    component.order.set('combined'); fixture.detectChanges();
    expect(component.filtered().map(p => p.id)).toEqual([4, 2, 1, 3]);
    TestBed.inject(ValuePrivacy).hidden.set(true); fixture.detectChanges();
    expect(fixture.nativeElement.textContent).not.toContain('60,00%');
    expect(fixture.nativeElement.textContent).not.toContain('50,00%');
  });

  it('shows both metrics for every instrument, separates currencies and preserves privacy', () => {
    TestBed.configureTestingModule({ imports: [PositionPerformance], providers: [brazilianLocaleProvider] });
    const fixture = TestBed.createComponent(PositionPerformance);
    fixture.componentRef.setInput('positions', [
      { id: 1, assetId: 11, name: 'Empresa', ticker: 'ACAO', currencyCode: 'BRL', quantity: '2', instrumentClass: 'general', investedAmount: '20', income: '5', pricePerformance: { averagePrice: '10', unitPrice: '12', variation: '0.2' }, returnPerformance: { incomeRatio: '0.25', combinedRatio: '0.45' } },
      { id: 2, assetId: 12, name: 'Fundo', ticker: 'FII', currencyCode: 'BRL', quantity: '2', instrumentClass: 'fii', assetCategoryId: 2, assetCategoryName: 'Fundos', investedAmount: '100', income: '15', returnPerformance: { incomeRatio: '0.15', combinedRatio: '0.25' } },
      { id: 3, assetId: 13, name: 'REIT', ticker: 'REIT', currencyCode: 'USD', quantity: '2', instrumentClass: 'reit', assetCategoryId: 2, assetCategoryName: 'Fundos', investedAmount: '200', income: '20', pricePerformance: { averagePrice: '100', unitPrice: '170', variation: '0.7' }, returnPerformance: { incomeRatio: '0.1', combinedRatio: '0.8' } },
      { id: 4, assetId: 14, name: 'Vendida', ticker: 'ZERO', currencyCode: 'BRL', quantity: '0' }
    ]);
    const privacy = TestBed.inject(ValuePrivacy); privacy.hidden.set(false); fixture.detectChanges();
    expect(fixture.componentInstance.preview().map(p => p.assetId)).toEqual([13, 11, 12]);
    expect(fixture.componentInstance.priceMaximum().get('BRL')).toBe(12);
    expect(fixture.componentInstance.priceMaximum().get('USD')).toBe(170);
    expect(fixture.componentInstance.incomeMaximum().get('BRL')).toBe(100);
    expect(fixture.componentInstance.incomeMaximum().get('USD')).toBe(200);
    expect(fixture.nativeElement.querySelector('[data-position-id="1"]').textContent).toMatch(/BRL\s12,00/);
    expect(fixture.nativeElement.querySelector('[data-position-id="3"]').textContent).toMatch(/USD\s170,00/);
    fixture.componentInstance.selectedCurrency.set('BRL'); fixture.detectChanges();
    expect(fixture.componentInstance.preview().map(p => p.assetId)).toEqual([11, 12]);
    expect(fixture.nativeElement.querySelectorAll('.price-comparison')).toHaveLength(2);
    expect(fixture.nativeElement.querySelectorAll('.income-comparison')).toHaveLength(2);
    expect(fixture.nativeElement.textContent).toContain('20,00%');
    fixture.componentInstance.selectedCurrency.set('USD'); fixture.detectChanges();
    expect(fixture.componentInstance.preview().map(p => p.assetId)).toEqual([13]);
    fixture.componentInstance.selectedCurrency.set(''); fixture.detectChanges();
    expect(fixture.componentInstance.preview()).toHaveLength(3);
    fixture.componentInstance.selectedCurrency.set('USD'); fixture.detectChanges();
    privacy.hidden.set(true); fixture.detectChanges();
    expect(fixture.componentInstance.width('200', 200)).toBe(0);
    expect(fixture.nativeElement.textContent).not.toContain('200,00');
    expect(fixture.nativeElement.textContent).not.toContain('20,00');
    fixture.componentInstance.selectedCategory.set('name:');
    fixture.detectChanges();
    expect(fixture.componentInstance.preview()).toEqual([]);
    expect(fixture.nativeElement.textContent).toContain('Nenhuma posição');
    expect(fixture.nativeElement.querySelector('button').disabled).toBe(false);
    fixture.componentRef.setInput('positions', []); fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('button').disabled).toBe(true);
  });
});
