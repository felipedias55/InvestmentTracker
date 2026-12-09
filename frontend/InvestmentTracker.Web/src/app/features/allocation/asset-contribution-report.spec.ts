import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AssetContributionReport } from './asset-contribution-report';
import { brazilianLocaleProvider } from '../../core/locale';

describe('AssetContributionReport', () => {
  it('shows funded suggestions first and retains unfunded explanations inside details', () => {
    TestBed.configureTestingModule({ imports: [AssetContributionReport], providers: [provideRouter([]), brazilianLocaleProvider] });
    const fixture = TestBed.createComponent(AssetContributionReport);
    const asset = { assetId: 1, ticker: 'TEST', amount: '100', currency: 'BRL', currencyAmount: '100', decision: 'reinforce', reason: 'Abaixo da meta', currentCompanyWeight: 0.1, projectedCompanyWeight: 0.2, targetCompanyWeight: 0.3, maximumCompanyWeight: null };
    fixture.componentRef.setInput('currency', 'BRL'); fixture.componentRef.setInput('portfolioId', 7);
    fixture.componentRef.setInput('comparison', { budget: '100', reserved: '0', unallocatedReserve: '0', referenceDate: '2026-12-04', scenarios: [{ mode: 'holdings', allocated: '100', unallocated: '0', groups: [], assets: [{ ...asset, assetId: 2, ticker: 'WAIT', amount: '0', reason: 'Acima da meta', decision: 'hold' }, asset] }] });
    fixture.detectChanges();
    expect(fixture.componentInstance.funded().map(a => a.ticker)).toEqual(['TEST']);
    expect(fixture.nativeElement.querySelector('a').getAttribute('href')).toContain('assetId=1');
    expect(fixture.nativeElement.textContent).toContain('Acima da meta');
    expect(fixture.nativeElement.querySelector('h2').textContent).toContain('Sugestões de ativos');
  });
});
