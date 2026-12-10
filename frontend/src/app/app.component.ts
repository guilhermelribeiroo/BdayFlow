import { Component, ChangeDetectionStrategy } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ConfirmDialog } from 'primeng/confirmdialog';
import { Toast } from 'primeng/toast';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Toast, ConfirmDialog],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <header class="topo">
      <a class="marca" routerLink="/usuarios">BdayFlow</a>
      <nav aria-label="Principal">
        <a routerLink="/usuarios" routerLinkActive="ativo">Usuários</a>
        <a routerLink="/notificacoes" routerLinkActive="ativo">Notificações</a>
      </nav>
    </header>
    <main class="conteudo"><router-outlet /></main>
    <p-toast position="top-right" />
    <p-confirmdialog />
  `,
})
export class AppComponent {}
