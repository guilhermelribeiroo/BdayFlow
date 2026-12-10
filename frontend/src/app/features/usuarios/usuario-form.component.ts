import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, input, signal, ChangeDetectionStrategy } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MenuItem, MessageService } from 'primeng/api';
import { Button } from 'primeng/button';
import { Dialog } from 'primeng/dialog';
import { Steps } from 'primeng/steps';
import { CriarUsuarioRequest, Endereco, EnderecoRequest, UsuarioRequest } from '../../core/models/api.models';
import { UsuarioService } from '../../core/services/usuario.service';
import { rotuloGenero } from '../../core/utils/constantes';
import { formatarCep, fromIsoDate, toIsoDate } from '../../core/utils/datas';
import { aplicarErrosApi, errosDeCampo } from '../../core/utils/erros-api';
import { criarFormDadosPessoais, criarFormEndereco } from '../../core/utils/validators';
import { EnderecoFormComponent } from '../../shared/endereco-form.component';
import { UsuarioDadosPessoaisComponent } from './usuario-dados-pessoais.component';
import { UsuarioEnderecosComponent } from './usuario-enderecos.component';

/**
 * Cadastro (2 etapas + confirmação) e edição (dados pessoais + gerenciamento de endereços).
 * - Cadastro: nada é enviado à API antes da confirmação no resumo.
 * - Edição: etapa 1 salva dados pessoais (PUT); etapa 2 gerencia vários endereços e o principal.
 */
@Component({
  selector: 'app-usuario-form',
  imports: [
    ReactiveFormsModule, DatePipe, Button, Dialog, Steps, EnderecoFormComponent,
    UsuarioDadosPessoaisComponent, UsuarioEnderecosComponent,
  ],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <div class="cabecalho-pagina">
      <h1>{{ editando() ? 'Editar usuário' : 'Novo usuário' }}</h1>
    </div>

    <section class="painel">
      <p-steps [model]="etapas" [activeIndex]="etapa()" [readonly]="true" />

      @if (etapa() === 0) {
        <app-usuario-dados-pessoais [form]="dados" />
        <div class="acoes">
          <p-button label="Cancelar" severity="secondary" [outlined]="true" (onClick)="voltarParaLista()" />
          <p-button [label]="editando() ? 'Salvar e continuar' : 'Próximo'" icon="pi pi-arrow-right" iconPos="right"
                    [disabled]="dados.invalid" [loading]="salvando()" (onClick)="avancar()" />
        </div>
      } @else if (!editando()) {
        <div style="margin-top: 1.25rem">
          <app-endereco-form [form]="endereco" />
        </div>
        <div class="acoes">
          <p-button label="Voltar" icon="pi pi-arrow-left" severity="secondary" [outlined]="true" (onClick)="etapa.set(0)" />
          <p-button label="Salvar" icon="pi pi-check" [disabled]="endereco.invalid" (onClick)="abrirResumo()" />
        </div>
      } @else {
        <app-usuario-enderecos [usuarioId]="usuarioId()" [enderecos]="enderecos()"
                               (enderecosAlterados)="aoAlterarEnderecos()" />
        <div class="acoes">
          <p-button label="Voltar" icon="pi pi-arrow-left" severity="secondary" [outlined]="true" (onClick)="etapa.set(0)" />
          <p-button label="Concluir" icon="pi pi-check" (onClick)="voltarParaLista()" />
        </div>
      }
    </section>

    <!-- Resumo antes de enviar (cadastro) -->
    <p-dialog header="Confirmar cadastro" [(visible)]="resumoVisivel" [modal]="true" [style]="{ width: '34rem', maxWidth: '95vw' }">
      <dl class="resumo">
        <dt>Nome</dt><dd>{{ dados.value.nome }} {{ dados.value.sobrenome }}</dd>
        <dt>E-mail</dt><dd>{{ dados.value.email }}</dd>
        <dt>Gênero</dt><dd>{{ dados.value.genero ? rotulo(dados.value.genero) : '' }}</dd>
        <dt>Nascimento</dt><dd>{{ dados.value.dataNascimento | date: 'dd/MM/yyyy' }}</dd>
        <dt>Endereço</dt>
        <dd>{{ endereco.value.logradouro }}, {{ endereco.value.numero }}{{ endereco.value.complemento ? ' – ' + endereco.value.complemento : '' }}<br />
          {{ endereco.value.bairro }} – {{ endereco.value.cidade }}/{{ endereco.value.uf }}<br />CEP {{ cep(endereco.value.cep ?? '') }}</dd>
      </dl>
      <ng-template #footer>
        <p-button label="Revisar" severity="secondary" [outlined]="true" (onClick)="resumoVisivel = false" />
        <p-button label="Confirmar e salvar" icon="pi pi-check" [loading]="salvando()" (onClick)="criar()" />
      </ng-template>
    </p-dialog>
  `,
})
export class UsuarioFormComponent implements OnInit {
  readonly id = input<string>();

  private readonly api = inject(UsuarioService);
  private readonly router = inject(Router);
  private readonly toast = inject(MessageService);

  readonly editando = computed(() => !!this.id());
  readonly usuarioId = computed(() => Number(this.id()));
  readonly etapas: MenuItem[] = [{ label: 'Dados pessoais' }, { label: 'Endereço' }];
  readonly rotulo = rotuloGenero;
  readonly cep = formatarCep;

  readonly dados = criarFormDadosPessoais();
  readonly endereco = criarFormEndereco();

  readonly etapa = signal(0);
  readonly salvando = signal(false);
  readonly enderecos = signal<Endereco[]>([]);

  resumoVisivel = false;

  ngOnInit() {
    const id = this.id();
    if (id) this.carregar(Number(id));
  }

  private carregar(id: number) {
    this.api.obter(id).subscribe((u) => {
      this.dados.patchValue({
        nome: u.nome, sobrenome: u.sobrenome, email: u.email, genero: u.genero, dataNascimento: fromIsoDate(u.dataNascimento),
      });
      this.enderecos.set(u.enderecos);
    });
  }

  aoAlterarEnderecos() {
    const id = this.id();
    if (id) this.carregar(Number(id));
  }

  voltarParaLista() { this.router.navigate(['/usuarios']); }

  // ---------- etapa 1 ----------
  avancar() {
    if (this.dados.invalid) { this.dados.markAllAsTouched(); return; }
    if (!this.editando()) { this.etapa.set(1); return; }
    this.salvando.set(true);
    this.api.atualizar(Number(this.id()), this.payloadDados()).subscribe({
      next: () => {
        this.salvando.set(false);
        this.toast.add({ severity: 'success', summary: 'Dados pessoais atualizados', life: 3000 });
        this.etapa.set(1);
      },
      error: (e) => this.tratarErro(e),
    });
  }

  private payloadDados(): UsuarioRequest {
    const v = this.dados.getRawValue();
    return {
      nome: v.nome.trim(), sobrenome: v.sobrenome.trim(), email: v.email.trim(),
      genero: v.genero!, dataNascimento: toIsoDate(v.dataNascimento!),
    };
  }

  // ---------- cadastro ----------
  abrirResumo() {
    if (this.endereco.invalid) { this.endereco.markAllAsTouched(); return; }
    this.resumoVisivel = true;
  }

  criar() {
    const req: CriarUsuarioRequest = { ...this.payloadDados(), enderecos: [{ ...this.payloadEndereco(), principal: true }] };
    this.salvando.set(true);
    this.api.criar(req).subscribe({
      next: () => {
        this.salvando.set(false);
        this.resumoVisivel = false;
        this.toast.add({ severity: 'success', summary: 'Usuário cadastrado', life: 3000 });
        this.voltarParaLista();
      },
      error: (e) => { this.resumoVisivel = false; this.tratarErro(e); },
    });
  }

  // ---------- endereço inicial do cadastro ----------
  private payloadEndereco(): EnderecoRequest {
    const v = this.endereco.getRawValue();
    return { ...v, complemento: v.complemento.trim() || null };
  }

  // ---------- erros da API ----------
  private tratarErro(e: unknown) {
    this.salvando.set(false);
    const erros = errosDeCampo(e);
    if (!erros) return; // o interceptor já exibiu o toast
    const orfas = aplicarErrosApi(erros, (campo) => {
      if (campo.startsWith('enderecos[') || !this.dados.contains(campo)) return this.endereco.get(campo.split('.').pop()!);
      return this.dados.get(campo);
    });
    if (orfas.length) this.toast.add({ severity: 'warn', summary: 'Dados inválidos', detail: orfas.join(' '), life: 6000 });
    if (!this.editando()) this.etapa.set(Object.keys(erros).some((k) => this.dados.contains(k)) ? 0 : 1);
  }
}
