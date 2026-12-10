import { Component, inject, input, output, signal, ChangeDetectionStrategy } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { ConfirmationService, MessageService } from 'primeng/api';
import { Button } from 'primeng/button';
import { Dialog } from 'primeng/dialog';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { Endereco, EnderecoRequest } from '../../core/models/api.models';
import { UsuarioService } from '../../core/services/usuario.service';
import { formatarCep } from '../../core/utils/datas';
import { aplicarErrosApi, errosDeCampo } from '../../core/utils/erros-api';
import { criarFormEndereco } from '../../core/utils/validators';
import { EnderecoFormComponent } from '../../shared/endereco-form.component';

@Component({
  selector: 'app-usuario-enderecos',
  imports: [ReactiveFormsModule, Button, Dialog, TableModule, Tag, EnderecoFormComponent],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <div style="margin-top: 1.25rem">
      <div class="cabecalho-pagina">
        <strong>Endereços</strong>
        <p-button label="Novo endereço" icon="pi pi-plus" size="small" (onClick)="abrirEndereco()" />
      </div>
      <p-table [value]="enderecos()" [scrollable]="true" [tableStyle]="{ 'min-width': '36rem' }">
        <ng-template #header><tr><th>CEP</th><th>Endereço</th><th>Cidade/UF</th><th></th><th style="width: 11rem">Ações</th></tr></ng-template>
        <ng-template #body let-e>
          <tr>
            <td>{{ cep(e.cep) }}</td>
            <td>{{ e.logradouro }}, {{ e.numero }}{{ e.complemento ? ' – ' + e.complemento : '' }} – {{ e.bairro }}</td>
            <td>{{ e.cidade }}/{{ e.uf }}</td>
            <td>@if (e.principal) { <p-tag value="Principal" severity="success" /> }</td>
            <td>
              @if (!e.principal) {
                <p-button icon="pi pi-star" [text]="true" [rounded]="true" ariaLabel="Tornar principal" (onClick)="tornarPrincipal(e)" />
              }
              <p-button icon="pi pi-pencil" [text]="true" [rounded]="true" ariaLabel="Editar endereço" (onClick)="abrirEndereco(e)" />
              <p-button icon="pi pi-trash" [text]="true" [rounded]="true" severity="danger" ariaLabel="Excluir endereço"
                        [disabled]="enderecos().length === 1" (onClick)="excluirEndereco(e)" />
            </td>
          </tr>
        </ng-template>
      </p-table>
    </div>

    <p-dialog [header]="enderecoEmEdicao ? 'Editar endereço' : 'Novo endereço'" [(visible)]="enderecoVisivel" [modal]="true"
              [style]="{ width: '42rem', maxWidth: '95vw' }">
      @if (enderecoVisivel) { <app-endereco-form [form]="formulario" [mostrarPrincipal]="true" /> }
      <ng-template #footer>
        <p-button label="Cancelar" severity="secondary" [outlined]="true" (onClick)="enderecoVisivel = false" />
        <p-button label="Salvar endereço" icon="pi pi-check" [disabled]="formulario.invalid" [loading]="salvando()"
                  (onClick)="salvarEndereco()" />
      </ng-template>
    </p-dialog>
  `,
})
export class UsuarioEnderecosComponent {
  readonly usuarioId = input.required<number>();
  readonly enderecos = input.required<Endereco[]>();
  readonly enderecosAlterados = output<void>();

  private readonly api = inject(UsuarioService);
  private readonly confirmacao = inject(ConfirmationService);
  private readonly toast = inject(MessageService);

  readonly formulario = criarFormEndereco();
  readonly cep = formatarCep;
  readonly salvando = signal(false);

  enderecoVisivel = false;
  enderecoEmEdicao: Endereco | null = null;

  abrirEndereco(endereco?: Endereco) {
    this.enderecoEmEdicao = endereco ?? null;
    this.formulario.reset({ principal: this.enderecos().length === 0 }, { emitEvent: false });
    if (endereco) {
      this.formulario.patchValue({ ...endereco, complemento: endereco.complemento ?? '' }, { emitEvent: false });
    }
    this.formulario.markAsUntouched();
    this.enderecoVisivel = true;
  }

  salvarEndereco() {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }
    const request = this.payloadEndereco();
    const operacao = this.enderecoEmEdicao
      ? this.api.atualizarEndereco(this.usuarioId(), this.enderecoEmEdicao.id, request)
      : this.api.adicionarEndereco(this.usuarioId(), request);

    this.salvando.set(true);
    operacao.subscribe({
      next: () => {
        this.salvando.set(false);
        this.enderecoVisivel = false;
        this.toast.add({ severity: 'success', summary: 'Endereço salvo', life: 3000 });
        this.enderecosAlterados.emit();
      },
      error: (e) => this.tratarErro(e, true),
    });
  }

  tornarPrincipal(endereco: Endereco) {
    const { id, usuarioId, ...request } = endereco;
    this.api.atualizarEndereco(this.usuarioId(), id, { ...request, principal: true }).subscribe({
      next: () => {
        this.toast.add({ severity: 'success', summary: 'Endereço principal atualizado', life: 3000 });
        this.enderecosAlterados.emit();
      },
      error: (e) => this.tratarErro(e),
    });
  }

  excluirEndereco(endereco: Endereco) {
    this.confirmacao.confirm({
      header: 'Excluir endereço',
      message: `Excluir o endereço ${endereco.logradouro}, ${endereco.numero}?`,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Excluir',
      rejectLabel: 'Cancelar',
      acceptButtonProps: { severity: 'danger' },
      accept: () =>
        this.api.removerEndereco(this.usuarioId(), endereco.id).subscribe({
          next: () => {
            this.toast.add({ severity: 'success', summary: 'Endereço excluído', life: 3000 });
            this.enderecosAlterados.emit();
          },
          error: (e) => this.tratarErro(e),
        }),
    });
  }

  private payloadEndereco(): EnderecoRequest {
    const value = this.formulario.getRawValue();
    return { ...value, complemento: value.complemento.trim() || null };
  }

  private tratarErro(error: unknown, associarCampos = false) {
    this.salvando.set(false);
    const erros = errosDeCampo(error);
    if (!erros) return;

    if (!associarCampos) {
      this.toast.add({
        severity: 'warn',
        summary: 'Não foi possível atualizar o endereço',
        detail: Object.values(erros).flat().join(' '),
        life: 6000,
      });
      return;
    }

    const orfas = aplicarErrosApi(erros, (campo) => this.formulario.get(campo.split('.').pop()!));
    if (orfas.length) {
      this.toast.add({ severity: 'warn', summary: 'Dados inválidos', detail: orfas.join(' '), life: 6000 });
    }
  }
}
