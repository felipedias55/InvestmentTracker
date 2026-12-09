import { DatePipe, NgTemplateOutlet, PercentPipe } from '@angular/common';
import { Component, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { PrivateCurrencyPipe, ValuePrivacy } from '../core/value-privacy';
import { Position } from '../features/portfolio/portfolio.service';
import { AssetIdentity } from './asset-identity';
import { EditPanel } from './edit-panel';

@Component({
  selector: 'app-position-performance',
  imports: [DatePipe, NgTemplateOutlet, PercentPipe, PrivateCurrencyPipe, AssetIdentity, EditPanel, MatButtonModule, MatFormFieldModule, MatInputModule],
  template: `
    <section [class.panel]="!embedded()" aria-label="Preço e proventos das posições">
      @if (!embedded()) { <h2>Preço e proventos das posições</h2> }
      <ng-container [ngTemplateOutlet]="filters" />
      <ng-container [ngTemplateOutlet]="comparison" [ngTemplateOutletContext]="{ all: false }" />
      <div class="comparison-actions">
        <p class="hint" role="status">Mostrando {{ preview().length }} de {{ filtered().length }} posições em {{ currency() || 'todas as moedas' }}.</p>
        <button mat-stroked-button type="button" aria-haspopup="dialog" [attr.aria-expanded]="detailsOpen()" [disabled]="!currencies().length" (click)="detailsOpen.set(true)">Ver mais</button>
      </div>
    </section>

    @if (detailsOpen()) {
      <app-edit-panel [editing]="true" [wide]="true" title="Preço e proventos · todas as posições" (closed)="detailsOpen.set(false)">
        <div class="performance-details">
          <ng-container [ngTemplateOutlet]="filters" />
          <p class="hint" role="status">{{ filtered().length }} posições em {{ currency() || 'todas as moedas' }} para os filtros selecionados.</p>
          <ng-container [ngTemplateOutlet]="comparison" [ngTemplateOutletContext]="{ all: true }" />
          <div class="comparison-actions"><button mat-stroked-button type="button" (click)="detailsOpen.set(false)">Fechar detalhes</button></div>
        </div>
      </app-edit-panel>
    }

    <ng-template #filters>
      <div class="comparison-filters">
        <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Moeda do comparativo</mat-label>
          <select matNativeControl [value]="currency()" (change)="selectedCurrency.set($any($event.target).value)">
            <option value="" [selected]="currency() === ''">Todas as moedas</option>
            @for (code of currencies(); track code) { <option [value]="code" [selected]="code === currency()">{{ code }}</option> }
          </select>
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Categoria do comparativo</mat-label>
          <select matNativeControl [value]="category()" (change)="selectedCategory.set($any($event.target).value)">
            <option value="">Todas as categorias</option>
            @for (item of categories(); track item.key) { <option [value]="item.key" [selected]="item.key === category()">{{ item.name }}</option> }
          </select>
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Ordenar posições por</mat-label>
          <select matNativeControl [value]="order()" (change)="order.set($any($event.target).value)">
            <option value="variation" [selected]="order() === 'variation'">Maior valorização percentual</option>
            <option value="income" [selected]="order() === 'income'">Maior percentual em proventos</option>
            <option value="combined" [selected]="order() === 'combined'">Maior ganho combinado (%)</option>
          </select>
        </mat-form-field>
      </div>
    </ng-template>

    <ng-template #comparison let-all="all">
      <p class="hint">Preços por unidade à esquerda; total investido e proventos acumulados à direita. Valores na moeda de cada ativo, com escalas separadas por moeda. A ordenação compara percentuais.</p>
      <div class="position-comparison" role="list" aria-label="Comparativo dos ativos">
        @for (position of all ? filtered() : preview(); track position.id) {
          @let priceScale = priceMaximum().get(position.currencyCode) ?? 0;
          @let incomeScale = incomeMaximum().get(position.currencyCode) ?? 0;
          <article role="listitem" [attr.data-position-id]="position.id">
            <div class="position-heading">
              <app-asset-identity [assetId]="position.assetId" [name]="position.name" [ticker]="position.ticker" [version]="position.imageVersion" />
              <span class="hint">{{ position.assetCategoryName || 'Sem categoria' }}</span>
            </div>
            <div class="position-metrics">
              <section class="price-comparison" [attr.aria-label]="'Preço de ' + position.ticker">
                <h3>Preço médio × atual</h3>
                <div class="series"><span>Preço médio</span><strong>{{ position.pricePerformance?.averagePrice == null ? 'Indisponível' : (position.pricePerformance!.averagePrice | currency:position.currencyCode:'code') }}</strong></div>
                <div class="track" aria-hidden="true"><span class="cost" [style.width.%]="width(position.pricePerformance?.averagePrice, priceScale)"></span></div>
                <div class="series"><span>Preço atual</span><strong>{{ position.pricePerformance?.unitPrice == null ? 'Indisponível' : (position.pricePerformance!.unitPrice | currency:position.currencyCode:'code') }}</strong></div>
                <div class="track" aria-hidden="true"><span class="current" [style.width.%]="width(position.pricePerformance?.unitPrice, priceScale)"></span></div>
                <p class="hint">Variação {{ privacy.hidden() ? '••••••' : position.pricePerformance?.variation == null ? 'indisponível' : (position.pricePerformance!.variation | percent:'1.2-2':'pt-BR') }} · {{ position.updatedOn ? ('Posição em ' + (position.updatedOn | date:'dd/MM/yyyy':'UTC')) : 'Data da posição não informada' }}</p>
              </section>
              <section class="income-comparison" [attr.aria-label]="'Proventos de ' + position.ticker">
                <h3>Investido × proventos</h3>
                <div class="series"><span>Total investido</span><strong>{{ position.investedAmount == null ? 'Indisponível' : (position.investedAmount | currency:position.currencyCode:'code') }}</strong></div>
                <div class="track" aria-hidden="true"><span class="cost" [style.width.%]="width(position.investedAmount, incomeScale)"></span></div>
                <div class="series"><span>Proventos acumulados</span><strong>{{ position.income == null ? 'Indisponível' : (position.income | currency:position.currencyCode:'code') }}</strong></div>
                <div class="track" aria-hidden="true"><span class="income" [class.negative]="!privacy.hidden() && +position.income < 0" [style.width.%]="width(position.income, incomeScale)"></span></div>
                <p class="hint">Proventos sobre investido: {{ privacy.hidden() ? '••••••' : position.returnPerformance?.incomeRatio == null ? 'indisponível' : (position.returnPerformance!.incomeRatio | percent:'1.2-2':'pt-BR') }}</p>
                @if (order() === 'combined') { <p class="hint">Ganho combinado: {{ privacy.hidden() ? '••••••' : position.returnPerformance?.combinedRatio == null ? 'indisponível' : (position.returnPerformance!.combinedRatio | percent:'1.2-2':'pt-BR') }}</p> }
              </section>
            </div>
          </article>
        } @empty { <p class="empty">Nenhuma posição com quantidade positiva para os filtros selecionados.</p> }
      </div>
      <details class="calculation-help"><summary>Como os percentuais são calculados</summary>
        <p class="hint">Proventos (%) = (proventos acumulados ÷ total investido) × 100. Ganho combinado (%) = ((valor atual − total investido + proventos acumulados) ÷ total investido) × 100. Percentuais sem anualização, sobre o custo registrado da posição atual.</p>
        <p class="hint">Vendas e ajustes podem fazer os proventos abrangerem períodos diferentes da posição atual. Percentuais sem custo positivo ou sem dados ficam indisponíveis e aparecem no final da ordenação.</p>
      </details>
    </ng-template>
  `,
  styles: [`
    :host { display:block; min-width:0; }
    .panel { margin-block:24px; }
    .comparison-filters { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(210px,100%),1fr)); gap:12px; margin-bottom:16px; }
    article { padding-block:16px; border-top:1px solid var(--border); }
    .position-heading, .comparison-actions { display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between; gap:12px; }
    .position-metrics { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(260px,100%),1fr)); gap:12px 24px; }
    h3 { font-size:14px; margin:16px 0 12px; }
    .series { display:flex; flex-wrap:wrap; justify-content:space-between; gap:8px; margin-top:12px; }
    .track { height:8px; background:var(--border); border-radius:4px; margin-top:6px; overflow:hidden; }
    .track span { display:block; height:100%; }
    .cost { background:var(--muted); } .current { background:var(--chart-line); } .income { background:var(--chart-positive); } .negative { background:var(--chart-negative); }
    mat-form-field, .position-metrics section { min-width:0; width:100%; }
    .performance-details { padding:16px; }
    .hint { overflow-wrap:anywhere; }
    .calculation-help { margin-block:12px; } summary { cursor:pointer; }
  `]
})
export class PositionPerformance {
  readonly positions = input.required<readonly Position[]>();
  readonly embedded = input(false);
  readonly privacy = inject(ValuePrivacy);
  readonly selectedCurrency = signal('');
  readonly selectedCategory = signal('');
  readonly order = signal<'variation' | 'income' | 'combined'>('combined');
  readonly detailsOpen = signal(false);
  private readonly active = computed(() => this.positions().filter(position => Number(position.quantity) > 0));
  readonly currencies = computed(() => [...new Set(this.active().map(position => position.currencyCode))].sort());
  readonly currency = computed(() => this.currencies().includes(this.selectedCurrency()) ? this.selectedCurrency() : '');
  readonly categories = computed(() => [...new Map(this.active().map(position => [this.categoryKey(position), { key: this.categoryKey(position), name: position.assetCategoryName || 'Sem categoria' }])).values()]
    .sort((a, b) => a.name.localeCompare(b.name, 'pt-BR')));
  readonly category = computed(() => this.categories().some(category => category.key === this.selectedCategory()) ? this.selectedCategory() : '');
  readonly filtered = computed(() => this.active().filter(position => (!this.currency() || position.currencyCode === this.currency()) && (!this.category() || this.categoryKey(position) === this.category()))
    .sort((a, b) => this.score(b) - this.score(a) || a.ticker.localeCompare(b.ticker, 'pt-BR') || a.id - b.id));
  readonly preview = computed(() => this.filtered().slice(0, 5));
  readonly priceMaximum = computed(() => this.maxima(position => [Number(position.pricePerformance?.averagePrice ?? 0), Number(position.pricePerformance?.unitPrice ?? 0)]));
  readonly incomeMaximum = computed(() => this.maxima(position => [Number(position.investedAmount ?? 0), Math.abs(Number(position.income ?? 0))]));
  private maxima(values: (position: Position) => number[]) {
    const maximums = new Map<string, number>();
    for (const position of this.filtered()) maximums.set(position.currencyCode, Math.max(maximums.get(position.currencyCode) ?? 0, ...values(position)));
    return maximums;
  }
  private categoryKey(position: Position) { return position.assetCategoryId != null ? 'id:' + position.assetCategoryId : 'name:' + (position.assetCategoryName ?? ''); }
  private score(position: Position) {
    const value = this.order() === 'income' ? position.returnPerformance?.incomeRatio : this.order() === 'combined' ? position.returnPerformance?.combinedRatio : position.pricePerformance?.variation;
    return value == null ? Number.NEGATIVE_INFINITY : Number(value);
  }
  width(value: string | null | undefined, maximum: number) {
    if (this.privacy.hidden() || value == null || maximum <= 0) return 0;
    return Math.max(0, Math.min(100, Math.abs(Number(value)) / maximum * 100));
  }
}
