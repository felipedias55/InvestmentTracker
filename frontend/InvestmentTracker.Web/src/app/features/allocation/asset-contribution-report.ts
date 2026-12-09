import { DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { Component, computed, input, signal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { PrivateCurrencyPipe } from '../../core/value-privacy';
import { AssetComparison, AssetScenario } from './allocation.service';
import { RouterLink } from '@angular/router';
import { AssetIdentity } from '../../shared/asset-identity';
import { Position } from '../portfolio/portfolio.service';

@Component({
  selector: 'app-asset-contribution-report',
  imports: [DatePipe, DecimalPipe, PercentPipe, PrivateCurrencyPipe, MatButtonToggleModule, RouterLink, AssetIdentity],
  template: `
    <section class="panel">
      <h2>Sugestões de ativos para o aporte</h2>
      <p class="hint">Valores calculados conforme as metas, elegibilidade e regras do cenário selecionado.</p>
      <p>Restante para ações {{ comparison().budget | currency:currency():'code' }} · Reservas distribuídas {{ comparison().reserved | currency:currency():'code' }} · Referência {{ comparison().referenceDate | date:'dd/MM/yyyy':'UTC' }}</p>
      @if (+comparison().unallocatedReserve > 0) {
        <p>Reserva sem distribuição {{ comparison().unallocatedReserve | currency:currency():'code' }}</p>
      }
      <details><summary>Comparar resultados dos cenários</summary><div class="scenarios">
        @for (scenario of comparison().scenarios; track scenario.mode) {
          <article>
            <h3>{{ titles[scenario.mode] }}</h3>
            <p>Distribuído <strong>{{ scenario.allocated | currency:currency():'code' }}</strong></p>
            <p>Saldo <strong>{{ scenario.unallocated | currency:currency():'code' }}</strong></p>
            @if (scenario.groups.length) {
              <p>Desvio de categoria {{ gap(scenario, 'category') * 100 | number:'1.2-2' }} p.p.</p>
              <p>Desvio de setor {{ gap(scenario, 'sector') * 100 | number:'1.2-2' }} p.p.</p>
            }
          </article>
        }
      </div>
      <p class="hint">O desvio soma as diferenças absolutas entre peso projetado e meta de cada grupo. Os cenários são alternativas para o mesmo aporte.</p>
      </details>
      <mat-button-toggle-group aria-label="Cenário em detalhes" [value]="mode()" (change)="selected.set($event.value)">
        @for (scenario of comparison().scenarios; track scenario.mode) {
          <mat-button-toggle [value]="scenario.mode">{{ titles[scenario.mode] }}</mat-button-toggle>
        }
      </mat-button-toggle-group>
      @if (detail(); as scenario) {
        <p class="scenario-total">Sugerido neste cenário: <strong>{{ scenario.allocated | currency:currency():'code' }}</strong> · Sem distribuição: <strong>{{ scenario.unallocated | currency:currency():'code' }}</strong></p>
        @if (scenario.groups.length) {
          <details>
            <summary>Pesos por categoria e setor</summary>
            <div class="scenarios">
              @for (group of scenario.groups; track group.dimension + group.groupId) {
                <article>
                  <strong>{{ group.dimension === 'category' ? 'Categoria' : 'Setor' }} · {{ group.name }}</strong>
                  <p>{{ group.currentWeight | percent:'1.2-2' }} → {{ group.projectedWeight | percent:'1.2-2' }} · Meta {{ group.targetWeight | percent:'1.2-2' }}</p>
                </article>
              }
            </div>
          </details>
        }
        @if (scenario.mode !== 'groups') {
          @for (asset of funded(); track asset.assetId) {
            <article class="asset">
              <div class="headline">
                <app-asset-identity [assetId]="asset.assetId" [name]="position(asset.assetId)?.name || asset.ticker" [ticker]="asset.ticker" [tickerOnly]="!position(asset.assetId)" [version]="position(asset.assetId)?.imageVersion" />
                @if (+asset.amount > 0) { <strong>{{ asset.amount | currency:currency():'code' }}</strong> }
              </div>
              <p><strong>{{ decisions[asset.decision] }}</strong></p>
              <p>{{ asset.reason }}</p>
              @if (asset.priceStatus && asset.priceStatus !== asset.reason) { <p>{{ asset.priceStatus }}</p> }
              <details><summary>Pesos e limites de {{ asset.ticker }}</summary>
              <p>Peso da empresa {{ asset.currentCompanyWeight | percent:'1.2-2' }} → {{ asset.projectedCompanyWeight | percent:'1.2-2' }}
                @if (asset.targetCompanyWeight !== null) { · Meta {{ asset.targetCompanyWeight | percent:'1.2-2' }} }
                @if (asset.maximumCompanyWeight !== null) { · Teto {{ asset.maximumCompanyWeight | percent:'1.2-2' }} }
              </p>
              </details>
              @if (asset.currency !== currency() && asset.currencyAmount !== null) {
                <p>Equivalente {{ asset.currencyAmount | currency:asset.currency:'code' }} @if (asset.staleRate) { · Câmbio anterior }</p>
              }
              @if (portfolioId()) { <a [routerLink]="'/trades'" [queryParams]="{ portfolioId: portfolioId(), assetId: asset.assetId, kind: 'buy' }">Registrar compra de {{ asset.ticker }}</a> }
            </article>
          } @empty { <p>Nenhum ativo recebeu valor neste cenário. Confira o saldo disponível e os motivos abaixo.</p> }
          @if (unfunded().length) { <details><summary>Ativos sem aporte sugerido ({{ unfunded().length }})</summary>
            @for (asset of unfunded(); track asset.assetId) { <article class="asset"><strong>{{ asset.ticker }} · {{ decisions[asset.decision] }}</strong><p>{{ asset.reason }}</p>@if (asset.priceStatus && asset.priceStatus !== asset.reason) { <p>{{ asset.priceStatus }}</p> }</article> }
          </details> }
        }
      }
    </section>
  `,
  styles: [`
    :host { display: block; }
    .scenarios { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(180px, 100%), 1fr)); gap: 12px; }
    article { padding: 12px; border: 1px solid var(--border); border-radius: 8px; }
    article p { margin: 4px 0; }
    article h3 { font-size: 1rem; margin: 0 0 8px; }
    .asset, details, mat-button-toggle-group { margin-block: 12px; }
    mat-button-toggle-group { display: inline-flex; flex-wrap: wrap; max-width: 100%; }
    .headline { display: flex; gap: 8px; justify-content: space-between; flex-wrap: wrap; }
    summary { cursor: pointer; margin-bottom: 8px; }
  `]
})
export class AssetContributionReport {
  readonly comparison = input.required<AssetComparison>();
  readonly currency = input.required<string>();
  readonly portfolioId = input<number | null>(null);
  readonly positions = input<readonly Position[]>([]);
  readonly initialMode = input<AssetScenario['mode']>('holdings');
  readonly selected = signal<AssetScenario['mode'] | null>(null);
  readonly mode = computed(() => this.selected() ?? this.initialMode());
  readonly detail = computed(() => this.comparison().scenarios.find(scenario => scenario.mode === this.mode()));
  readonly funded = computed(() => (this.detail()?.assets ?? []).filter(asset => Number(asset.amount) > 0).slice().sort((a, b) => Number(b.amount) - Number(a.amount)));
  readonly unfunded = computed(() => (this.detail()?.assets ?? []).filter(asset => !(Number(asset.amount) > 0)));
  position(id: number) { return this.positions().find(position => position.assetId === id); }
  readonly titles = { groups: 'Por grupos', holdings: 'Posições atuais', watchlist: 'Com candidatas' };
  readonly decisions = { reinforce: 'Reforçar posição', start: 'Iniciar posição', hold: 'Manter sem aportar', review: 'Aguardar revisão' };

  gap(scenario: AssetScenario, dimension: 'category' | 'sector'): number {
    return scenario.groups.filter(group => group.dimension === dimension)
      .reduce((sum, group) => sum + Math.abs(group.projectedWeight - group.targetWeight), 0);
  }
}
