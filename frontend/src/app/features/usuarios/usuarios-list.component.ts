import { Component, DestroyRef, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Select } from 'primeng/select';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { debounceTime } from 'rxjs';
import { Genero, UsuarioResumo } from '../../core/models/api.models';
import { UsuarioService } from '../../core/services/usuario.service';
import { GENEROS, MESES, PRIMEIRO_REGISTRO, TAMANHO_PAGINA_PADRAO, rotuloGenero } from '../../core/utils/constantes';
import { formatarData } from '../../core/utils/datas';

@Component({
  selector: 'app-usuarios-list',
  imports: [ReactiveFormsModule, RouterLink, TableModule, Button, InputText, Select],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <div class="cabecalho-pagina">
      <h1>Usuários</h1>
      <p-button label="Novo usuário" icon="pi pi-plus" routerLink="/usuarios/novo" />
    </div>

    <section class="painel">
      <form class="filtros" [formGroup]="filtros" role="search" aria-label="Filtros de usuários">
        <input pInputText formControlName="nome" placeholder="Nome" aria-label="Filtrar por nome" />
        <input pInputText formControlName="email" placeholder="E-mail" aria-label="Filtrar por e-mail" />
        <p-select formControlName="genero" [options]="generos" optionLabel="label" optionValue="value"
                  placeholder="Gênero" [showClear]="true" ariaLabel="Filtrar por gênero" />
        <p-select formControlName="mes" [options]="meses" optionLabel="label" optionValue="value"
                  placeholder="Mês de aniversário" [showClear]="true" ariaLabel="Filtrar por mês de aniversário" />
      </form>

      <p-table [value]="itens()" [lazy]="true" (onLazyLoad)="aoPaginar($event)" [paginator]="true"
               [rows]="tamanho()" [first]="primeiro()" [totalRecords]="total()" [loading]="carregando()"
               [rowsPerPageOptions]="[10, 25, 50]" [scrollable]="true" [tableStyle]="{ 'min-width': '42rem' }"
               currentPageReportTemplate="{first}–{last} de {totalRecords}" [showCurrentPageReport]="true"
               emptyMessage="Nenhum usuário encontrado.">
        <ng-template #header>
          <tr><th>Nome</th><th>E-mail</th><th>Gênero</th><th>Nascimento</th><th style="width: 8rem">Ações</th></tr>
        </ng-template>
        <ng-template #body let-u>
          <tr>
            <td>{{ u.nome }} {{ u.sobrenome }}</td>
            <td>{{ u.email }}</td>
            <td>{{ rotulo(u.genero) }}</td>
            <td>{{ data(u.dataNascimento) }}</td>
            <td>
              <p-button icon="pi pi-pencil" [text]="true" [rounded]="true" ariaLabel="Editar {{ u.nome }}"
                        [routerLink]="['/usuarios', u.id, 'editar']" />
              <p-button icon="pi pi-trash" [text]="true" [rounded]="true" severity="danger"
                        ariaLabel="Excluir {{ u.nome }}" (onClick)="confirmarExclusao(u)" />
            </td>
          </tr>
        </ng-template>
      </p-table>
    </section>
  `,
})
export class UsuariosListComponent {
  private readonly api = inject(UsuarioService);
  private readonly confirmacao = inject(ConfirmationService);
  private readonly toast = inject(MessageService);

  readonly generos = GENEROS;
  readonly meses = MESES;
  readonly rotulo = rotuloGenero;
  readonly data = formatarData;

  readonly itens = signal<UsuarioResumo[]>([]);
  readonly total = signal(0);
  readonly carregando = signal(false);
  readonly primeiro = signal(PRIMEIRO_REGISTRO);
  readonly tamanho = signal(TAMANHO_PAGINA_PADRAO);

  readonly filtros = new FormGroup({
    nome: new FormControl(''),
    email: new FormControl(''),
    genero: new FormControl<Genero | null>(null),
    mes: new FormControl<number | null>(null),
  });

  constructor() {
    this.filtros.valueChanges.pipe(debounceTime(350), takeUntilDestroyed(inject(DestroyRef))).subscribe(() => {
      this.primeiro.set(0);
      this.carregar();
    });
  }

  aoPaginar(e: TableLazyLoadEvent) {
    this.primeiro.set(e.first ?? PRIMEIRO_REGISTRO);
    this.tamanho.set(e.rows ?? TAMANHO_PAGINA_PADRAO);
    this.carregar();
  }

  private carregar() {
    const f = this.filtros.getRawValue();
    this.carregando.set(true);
    this.api
      .listar({
        nome: f.nome ?? '', email: f.email ?? '', genero: f.genero, mesAniversario: f.mes,
        pagina: Math.floor(this.primeiro() / this.tamanho()) + 1, tamanhoPagina: this.tamanho(),
      })
      .subscribe({
        next: (r) => { this.itens.set(r.items); this.total.set(r.total); this.carregando.set(false); },
        error: () => this.carregando.set(false),
      });
  }

  confirmarExclusao(u: UsuarioResumo) {
    this.confirmacao.confirm({
      header: 'Excluir usuário',
      message: `Excluir ${u.nome} ${u.sobrenome}? Os endereços também serão removidos.`,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Excluir',
      rejectLabel: 'Cancelar',
      acceptButtonProps: { severity: 'danger' },
      accept: () =>
        this.api.remover(u.id).subscribe(() => {
          this.toast.add({ severity: 'success', summary: 'Usuário excluído', life: 3000 });
          if (this.itens().length === 1 && this.primeiro() > 0) this.primeiro.update((p) => p - this.tamanho());
          this.carregar();
        }),
    });
  }
}
