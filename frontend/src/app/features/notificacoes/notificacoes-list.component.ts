import { Component, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MessageService } from 'primeng/api';
import { Button } from 'primeng/button';
import { DatePicker } from 'primeng/datepicker';
import { Select } from 'primeng/select';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { Notificacao, StatusNotificacao } from '../../core/models/api.models';
import { NotificacaoService } from '../../core/services/notificacao.service';
import { PRIMEIRO_REGISTRO, STATUS_NOTIFICACAO, TAMANHO_PAGINA_PADRAO } from '../../core/utils/constantes';
import { formatarData, toIsoDate } from '../../core/utils/datas';

@Component({
  selector: 'app-notificacoes-list',
  imports: [DatePipe, FormsModule, TableModule, Tag, Button, Select, DatePicker],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <div class="cabecalho-pagina">
      <h1>Notificações</h1>
      <p-button label="Executar rotina agora" icon="pi pi-send" [loading]="executando()" (onClick)="executar()" />
    </div>

    <section class="painel">
      <div class="filtros">
        <p-datepicker [(ngModel)]="data" (onSelect)="recarregar()" (onClear)="recarregar()" dateFormat="dd/mm/yy"
                      placeholder="Data de referência" [showClear]="true" [showIcon]="true" />
        <p-select [(ngModel)]="status" (onChange)="recarregar()" [options]="statuses" optionLabel="label"
                  optionValue="value" placeholder="Status" [showClear]="true" />
        <p-button label="Atualizar" icon="pi pi-refresh" severity="secondary" [outlined]="true" (onClick)="carregar()" />
      </div>

      <p-table [value]="itens()" [lazy]="true" (onLazyLoad)="aoPaginar($event)" [paginator]="true" [rows]="tamanho()"
               [first]="primeiro()" [totalRecords]="total()" [loading]="carregando()" [scrollable]="true"
               [tableStyle]="{ 'min-width': '48rem' }" emptyMessage="Nenhuma notificação registrada.">
        <ng-template #header>
          <tr><th>Usuário</th><th>Referência</th><th>Status</th><th>Tentativas</th><th>Envio</th><th>Último erro</th></tr>
        </ng-template>
        <ng-template #body let-n>
          <tr>
            <td>{{ n.usuarioNome }}<br /><small>{{ n.email }}</small></td>
            <td>{{ formatar(n.dataReferencia) }}</td>
            <td><p-tag [value]="n.status" [severity]="severidade(n.status)" /></td>
            <td>{{ n.tentativas }}</td>
            <td>{{ n.dataEnvio ? (n.dataEnvio | date: 'dd/MM/yyyy HH:mm') : '—' }}</td>
            <td>{{ n.erro || '—' }}</td>
          </tr>
        </ng-template>
      </p-table>
    </section>
  `,
})
export class NotificacoesListComponent {
  private readonly api = inject(NotificacaoService);
  private readonly toast = inject(MessageService);

  readonly statuses = [...STATUS_NOTIFICACAO];
  readonly formatar = formatarData;
  data: Date | null = null;
  status: StatusNotificacao | null = null;

  readonly itens = signal<Notificacao[]>([]);
  readonly total = signal(0);
  readonly carregando = signal(false);
  readonly executando = signal(false);
  readonly primeiro = signal(PRIMEIRO_REGISTRO);
  readonly tamanho = signal(TAMANHO_PAGINA_PADRAO);

  severidade(s: StatusNotificacao) {
    return s === 'Enviado' ? 'success' : s === 'Falha' ? 'danger' : 'warn';
  }

  aoPaginar(e: TableLazyLoadEvent) {
    this.primeiro.set(e.first ?? PRIMEIRO_REGISTRO);
    this.tamanho.set(e.rows ?? TAMANHO_PAGINA_PADRAO);
    this.carregar();
  }

  recarregar() { this.primeiro.set(0); this.carregar(); }

  carregar() {
    this.carregando.set(true);
    this.api
      .listar({
        data: this.data ? toIsoDate(this.data) : null, status: this.status,
        pagina: Math.floor(this.primeiro() / this.tamanho()) + 1, tamanhoPagina: this.tamanho(),
      })
      .subscribe({
        next: (r) => { this.itens.set(r.items); this.total.set(r.total); this.carregando.set(false); },
        error: () => this.carregando.set(false),
      });
  }

  executar() {
    this.executando.set(true);
    this.api.executarRotina(this.data ? toIsoDate(this.data) : undefined).subscribe({
      next: () => {
        this.executando.set(false);
        this.toast.add({
          severity: 'success', summary: 'Rotina enviada para a fila',
          detail: 'Os e-mails chegam à caixa do Mailpit em instantes. Use "Atualizar" para ver o status.', life: 6000,
        });
      },
      error: () => this.executando.set(false),
    });
  }
}
