import { Component, DestroyRef, computed, inject, input, model, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { forkJoin } from 'rxjs';
import { formatBrazilianNumber, parseBrazilianNumber } from '../../core/brazilian-number';
import { apiError } from '../../core/services/api-error';
import { Asset, AssetService } from '../assets/asset.service';
import { CatalogService } from '../catalogs/catalog.service';
import { Position } from '../portfolio/portfolio.service';

export interface CompanyRuleDraft {
  assetIds: number[];
  targetPercentage: string;
  tolerance: string;
  maximumPercentage: string;
}

export interface WatchlistDraft {
  assetId: number;
  approved: boolean;
  minimumEntryAmount: string;
}

export interface PurchaseRangeDraft {
  assetId: number;
  currency: string;
  minimumPrice: string;
  maximumPrice: string;
  reviewBy: string;
  observedPrice: string;
  observedOn: string;
}

export function validPurchaseRanges(ranges: PurchaseRangeDraft[]): boolean {
  const positivePrice = (value: string) => /^(?:\d+|\d{1,3}(?:\.\d{3})+)(?:,\d{1,6})?$/.test(value)
    && Number(parseBrazilianNumber(value)) > 0
    && parseBrazilianNumber(value).split('.')[0].replace(/^0+/, '').length <= 15;
  const date = (value: string) => !value || (/^\d{4}-\d{2}-\d{2}$/.test(value) && value >= '1900-01-01');
  return ranges.length <= 200 && new Set(ranges.map(range => range.assetId)).size === ranges.length
    && ranges.every(range => /^[A-Z]{3}$/.test(range.currency) && positivePrice(range.maximumPrice)
      && (!range.minimumPrice || positivePrice(range.minimumPrice)
        && Number(parseBrazilianNumber(range.minimumPrice)) <= Number(parseBrazilianNumber(range.maximumPrice)))
      && !!range.observedPrice === !!range.observedOn && (!range.observedPrice || positivePrice(range.observedPrice))
      && date(range.observedOn) && date(range.reviewBy));
}

export function validAssetPlanning(rules: CompanyRuleDraft[], watchlist: WatchlistDraft[]): boolean {
  const validPercentage = (value: string) => !value ||
    (/^\d+(?:,\d{1,2})?$/.test(value) && Number(parseBrazilianNumber(value)) <= 100);
  const ids = rules.flatMap(rule => rule.assetIds);
  const targetCents = rules.reduce((total, rule) => total + Math.round(Number(parseBrazilianNumber(rule.targetPercentage)) * 100), 0);
  return rules.length <= 200 && ids.length <= 500 && new Set(ids).size === ids.length && targetCents <= 10000
    && rules.every(rule => rule.assetIds.length > 0 && rule.assetIds.length <= 20
      && [rule.targetPercentage, rule.tolerance, rule.maximumPercentage].every(validPercentage)
      && (!!rule.targetPercentage || (!!rule.maximumPercentage && !rule.tolerance))
      && (!rule.targetPercentage || !rule.maximumPercentage
        || Number(parseBrazilianNumber(rule.targetPercentage)) <= Number(parseBrazilianNumber(rule.maximumPercentage))))
    && watchlist.length <= 200 && new Set(watchlist.map(entry => entry.assetId)).size === watchlist.length
    && watchlist.every(entry => !entry.minimumEntryAmount ||
      (/^\d+(?:\.\d{3})*(?:,\d{1,2})?$/.test(entry.minimumEntryAmount)
        && parseBrazilianNumber(entry.minimumEntryAmount).split('.')[0].replace(/^0+/, '').length <= 15));
}

@Component({
  selector: 'app-asset-planning-editor',
  imports: [MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatInputModule, MatSelectModule],
  template: `
    <details (toggle)="loadCatalog($any($event.target).open)">
      <summary>Metas por empresa e lista de acompanhamento</summary>
      <p class="hint">Use metas por categoria e setor para comparar a distribuição por ativo após as reservas.</p>
      @if (loading()) { <p role="status">Carregando ativos…</p> }
      @if (error()) {
        <p role="alert">{{ error() }}</p>
        <button mat-button type="button" (click)="loadCatalog(true)">Tentar novamente</button>
      }
      <h3>Metas por empresa</h3>
      <p class="hint">Agrupe tickers da mesma empresa. A faixa é a tolerância em pontos percentuais em torno da meta.</p>
      @for (rule of companyRules(); track rule.assetIds[0]) {
        <div class="entry">
          <strong>{{ label(rule.assetIds[0]) }}</strong>
          <span>Peso atual: {{ currentWeight(rule.assetIds) }}</span>
          @for (id of rule.assetIds.slice(1); track id) {
            <div>{{ label(id) }} <button mat-button type="button" (click)="unlink(rule, id)">Desvincular ticker</button></div>
          }
          <div class="fields">
            <mat-form-field appearance="outline"><mat-label>Meta (%)</mat-label>
              <input matInput inputmode="decimal" [value]="rule.targetPercentage" (input)="editRule(rule, {targetPercentage: $any($event.target).value})" />
            </mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Tolerância (p.p.)</mat-label>
              <input matInput inputmode="decimal" [value]="rule.tolerance" (input)="editRule(rule, {tolerance: $any($event.target).value})" />
            </mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Teto (%)</mat-label>
              <input matInput inputmode="decimal" [value]="rule.maximumPercentage" (input)="editRule(rule, {maximumPercentage: $any($event.target).value})" />
            </mat-form-field>
          </div>
          @if (companyChoices().length && rule.assetIds.length < 20) {
            <mat-form-field appearance="outline"><mat-label>Vincular ticker da mesma empresa</mat-label>
              <mat-select (selectionChange)="link(rule, $event.value)" [value]="null">
                @for (asset of companyChoices(); track asset.id) {
                  <mat-option [value]="asset.id">{{ asset.ticker }} · {{ asset.name }}</mat-option>
                }
              </mat-select>
            </mat-form-field>
          }
          <button mat-button type="button" (click)="removeRule(rule)">Remover regra</button>
        </div>
      }
      <mat-form-field appearance="outline"><mat-label>Adicionar regra por empresa</mat-label>
        <mat-select (selectionChange)="addRule($event.value)" [value]="null" [disabled]="!companyChoices().length">
          @for (asset of companyChoices(); track asset.id) {
            <mat-option [value]="asset.id">{{ asset.ticker }} · {{ asset.name }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <h3>Lista de acompanhamento</h3>
      <p class="hint">Selecione ativos de tipo geral já cadastrados e aprove os que poderão receber um aporte inicial.</p>
      @for (entry of watchlist(); track entry.assetId) {
        <div class="entry">
          <strong>{{ label(entry.assetId) }}</strong>
          <div class="fields">
            <mat-checkbox [checked]="entry.approved" (change)="editEntry(entry, {approved: $event.checked})">Aprovada para simular</mat-checkbox>
            <mat-form-field appearance="outline"><mat-label>Entrada mínima ({{ currency() }})</mat-label>
              <input matInput inputmode="decimal" [value]="entry.minimumEntryAmount"
                (input)="editEntry(entry, {minimumEntryAmount: $any($event.target).value})" />
            </mat-form-field>
          </div>
          <button mat-button type="button" (click)="removeEntry(entry)">Remover candidata</button>
        </div>
      }
      <mat-form-field appearance="outline"><mat-label>Adicionar candidata</mat-label>
        <mat-select (selectionChange)="addEntry($event.value)" [value]="null" [disabled]="!watchlistChoices().length">
          @for (asset of watchlistChoices(); track asset.id) {
            <mat-option [value]="asset.id">{{ asset.ticker }} · {{ asset.name }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <h3>Faixas de compra</h3>
      <p class="hint">Informe a faixa e a cotação observada na moeda do ticker. Uma cotação com mais de 7 dias ou uma revisão vencida pede conferência antes de sugerir aporte.</p>
      @for (range of purchaseRanges(); track range.assetId) {
        <div class="entry">
          <strong>{{ label(range.assetId) }} · {{ range.currency }}</strong>
          <div class="fields">
            <mat-form-field appearance="outline"><mat-label>Preço mínimo</mat-label><input matInput inputmode="decimal"
              [value]="range.minimumPrice" (input)="editRange(range, {minimumPrice: $any($event.target).value})" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Preço máximo</mat-label><input matInput inputmode="decimal"
              [value]="range.maximumPrice" (input)="editRange(range, {maximumPrice: $any($event.target).value})" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Preço observado</mat-label><input matInput inputmode="decimal"
              [value]="range.observedPrice" (input)="editRange(range, {observedPrice: $any($event.target).value})" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Data do preço observado</mat-label><input matInput type="date" min="1900-01-01"
              [value]="range.observedOn" (input)="editRange(range, {observedOn: $any($event.target).value})" /></mat-form-field>
            <mat-form-field appearance="outline"><mat-label>Revisar tese até</mat-label><input matInput type="date" min="1900-01-01"
              [value]="range.reviewBy" (input)="editRange(range, {reviewBy: $any($event.target).value})" /></mat-form-field>
          </div>
          <button mat-button type="button" (click)="removeRange(range)">Remover faixa</button>
        </div>
      }
      <mat-form-field appearance="outline"><mat-label>Adicionar faixa de compra</mat-label>
        <mat-select (selectionChange)="addRange($event.value)" [value]="null" [disabled]="!rangeChoices().length">
          @for (asset of rangeChoices(); track asset.id) {
            <mat-option [value]="asset">{{ asset.ticker }} · {{ asset.name }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      @if (!validRanges()) {
        <p class="notice" role="status">Informe um máximo positivo e, se houver mínimo, mantenha-o abaixo ou igual ao máximo. Informe a cotação observada e a data juntas.</p>
      }
      @if (!valid()) {
        <p class="notice" role="status">Confira os valores. Cada regra precisa de meta ou teto; a tolerância exige meta. A soma das metas pode chegar a 100%.</p>
      }
    </details>
  `,
  styles: [`
    :host { display: block; margin-block: 16px; }
    summary { cursor: pointer; }
    mat-form-field { width: 100%; min-width: 0; }
    .entry { border-top: 1px solid var(--border); padding-block: 12px; overflow-wrap: anywhere; }
    .entry strong { display: block; }
    .fields { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(150px, 100%), 1fr)); gap: 12px; align-items: center; margin-top: 8px; }
  `]
})
export class AssetPlanningEditor {
  private readonly assets = inject(AssetService);
  private readonly catalogs = inject(CatalogService);
  private readonly destroyRef = inject(DestroyRef);
  readonly companyRules = model.required<CompanyRuleDraft[]>();
  readonly watchlist = model.required<WatchlistDraft[]>();
  readonly purchaseRanges = model.required<PurchaseRangeDraft[]>();
  readonly positions = input.required<Position[]>();
  readonly currency = input.required<string>();
  readonly valid = computed(() => validAssetPlanning(this.companyRules(), this.watchlist()));
  readonly validRanges = computed(() => validPurchaseRanges(this.purchaseRanges()));
  readonly catalog = signal<Asset[] | null>(null);
  readonly currencyCodes = signal(new Map<number, string>());
  readonly loading = signal(false);
  readonly error = signal('');
  readonly companyChoices = computed(() => {
    const ids = new Set(this.companyRules().flatMap(rule => rule.assetIds));
    return (this.catalog() ?? []).filter(asset => !ids.has(asset.id));
  });
  readonly watchlistChoices = computed(() => {
    const ids = new Set([...this.watchlist().map(entry => entry.assetId),
      ...this.positions().filter(position => Number(position.quantity) > 0).map(position => position.assetId)]);
    return (this.catalog() ?? []).filter(asset => !ids.has(asset.id));
  });
  readonly rangeChoices = computed(() => {
    const ids = new Set(this.purchaseRanges().map(range => range.assetId));
    return (this.catalog() ?? []).filter(asset => !ids.has(asset.id) && this.currencyCodes().has(asset.currencyId));
  });

  loadCatalog(open: boolean) {
    if (!open || this.loading() || this.catalog()) return;
    this.loading.set(true);
    this.error.set('');
    forkJoin([this.assets.list(), this.catalogs.list('asset-types'), this.catalogs.list('currencies')]).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ([assets, types, currencies]) => {
        const eligibleTypes = new Set(types.filter(type => type.instrumentClass === 'general').map(type => type.id));
        this.currencyCodes.set(new Map(currencies.filter(item => !!item.code && /^[A-Z]{3}$/.test(item.code)).map(item => [item.id, item.code!])));
        this.catalog.set(assets.filter(asset => eligibleTypes.has(asset.assetTypeId))
          .sort((a, b) => a.ticker.localeCompare(b.ticker, 'pt-BR')));
        this.loading.set(false);
      },
      error: error => {
        this.error.set(apiError(error));
        this.loading.set(false);
      }
    });
  }

  label(id: number): string {
    const asset = this.catalog()?.find(asset => asset.id === id) ?? this.positions().find(position => position.assetId === id);
    return asset ? `${asset.ticker} · ${asset.name}` : `Ativo #${id}`;
  }

  currentWeight(assetIds: number[]): string {
    const positions = this.positions().filter(position => (position.instrumentClass ?? 'general') === 'general' && Number(position.quantity) > 0);
    if (positions.some(position => position.baseCurrentValue === null)) return 'Indisponível';
    const base = positions.reduce((total, position) => total + Number(position.baseCurrentValue), 0);
    if (base <= 0) return 'Sem base';
    const value = positions.filter(position => assetIds.includes(position.assetId))
      .reduce((total, position) => total + Number(position.baseCurrentValue), 0);
    return formatBrazilianNumber((value * 100 / base).toFixed(2)) + '%';
  }

  addRule(assetId: number) {
    this.companyRules.update(rules => [...rules, { assetIds: [assetId], targetPercentage: '', tolerance: '', maximumPercentage: '' }]);
  }

  editRule(rule: CompanyRuleDraft, changes: Partial<CompanyRuleDraft>) {
    this.companyRules.update(rules => rules.map(item => item === rule ? { ...item, ...changes } : item));
  }

  link(rule: CompanyRuleDraft, id: number) {
    this.editRule(rule, { assetIds: [...rule.assetIds, id] });
  }

  unlink(rule: CompanyRuleDraft, id: number) {
    this.editRule(rule, { assetIds: rule.assetIds.filter(assetId => assetId !== id) });
  }

  removeRule(rule: CompanyRuleDraft) {
    this.companyRules.update(rules => rules.filter(item => item !== rule));
  }

  addEntry(assetId: number) {
    this.watchlist.update(entries => [...entries, { assetId, approved: false, minimumEntryAmount: '' }]);
  }

  editEntry(entry: WatchlistDraft, changes: Partial<WatchlistDraft>) {
    this.watchlist.update(entries => entries.map(item => item === entry ? { ...item, ...changes } : item));
  }

  removeEntry(entry: WatchlistDraft) {
    this.watchlist.update(entries => entries.filter(item => item !== entry));
  }

  addRange(asset: Asset) {
    const currency = this.currencyCodes().get(asset.currencyId);
    if (!currency) return;
    this.purchaseRanges.update(ranges => [...ranges, { assetId: asset.id, currency, minimumPrice: '', maximumPrice: '',
      observedPrice: '', observedOn: '', reviewBy: '' }]);
  }

  editRange(range: PurchaseRangeDraft, changes: Partial<PurchaseRangeDraft>) {
    this.purchaseRanges.update(ranges => ranges.map(item => item === range ? { ...item, ...changes } : item));
  }

  removeRange(range: PurchaseRangeDraft) {
    this.purchaseRanges.update(ranges => ranges.filter(item => item !== range));
  }
}
