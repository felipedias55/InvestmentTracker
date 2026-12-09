import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { financeCatalogOptions } from './finance-catalog-options';

@Component({
  selector: 'app-finance-catalog-hub',
  imports: [RouterLink, MatButtonModule],
  template: `
    <header class="page-header">
      <p class="eyebrow">CADASTROS</p>
      <h1>Contas, cartões e categorias</h1>
      <a routerLink="/personal-finance">Voltar para a visão geral →</a>
    </header>
    <div class="catalog-grid">
      @for (item of items; track item.key) {
        <section class="panel">
          <h2>{{ item.label }}</h2>
          <p>{{ item.description }}</p>
          <a matButton="outlined" [routerLink]="item.key">Gerenciar {{ item.label.toLowerCase() }}</a>
        </section>
      }
    </div>
  `,
  styles: ['.catalog-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 260px), 1fr)); gap: 16px; }'],
})
export class FinanceCatalogHub {
  readonly items = financeCatalogOptions;
}
