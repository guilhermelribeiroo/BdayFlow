import { Component, DestroyRef, OnInit, inject, input, signal, ChangeDetectionStrategy } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormGroup, ReactiveFormsModule } from '@angular/forms';
import { InputMask } from 'primeng/inputmask';
import { InputText } from 'primeng/inputtext';
import { KeyFilter } from 'primeng/keyfilter';
import { Message } from 'primeng/message';
import { ProgressSpinner } from 'primeng/progressspinner';
import { Select } from 'primeng/select';
import { ToggleSwitch } from 'primeng/toggleswitch';
import { distinctUntilChanged, EMPTY, map, switchMap, tap } from 'rxjs';
import { CepService } from '../core/services/cep.service';
import { UFS } from '../core/utils/constantes';
import { criarFormEndereco, mensagemErro } from '../core/utils/validators';

export type EnderecoForm = ReturnType<typeof criarFormEndereco>;

/** Campos de endereço com consulta automática de CEP. Reutilizado no cadastro e na edição. */
@Component({
  selector: 'app-endereco-form',
  imports: [ReactiveFormsModule, InputMask, InputText, KeyFilter, Select, Message, ProgressSpinner, ToggleSwitch],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <form [formGroup]="form()" class="grade-form" (submit)="$event.preventDefault()">
      <div class="campo">
        <label for="cep">CEP</label>
        <p-inputmask inputId="cep" formControlName="cep" mask="99999-999" [unmask]="true" slotChar=""
                     placeholder="00000-000" [autoClear]="false" />
        @if (consultando()) {
          <span class="ajuda"><p-progressspinner strokeWidth="6" [style]="{ width: '1rem', height: '1rem' }" />
            Consultando CEP…</span>
        }
        @if (erro('cep'); as e) { <span class="erro">{{ e }}</span> }
      </div>

      @if (avisoCep(); as aviso) {
        <p-message class="largo" [severity]="aviso.tipo" size="small">{{ aviso.texto }}</p-message>
      }

      <div class="campo largo">
        <label for="logradouro">Logradouro</label>
        <input pInputText id="logradouro" formControlName="logradouro" />
        @if (erro('logradouro'); as e) { <span class="erro">{{ e }}</span> }
      </div>

      <div class="campo">
        <label for="numero">Número</label>
        <input pInputText id="numero" formControlName="numero" pKeyFilter="pint" inputmode="numeric" />
        @if (erro('numero'); as e) { <span class="erro">{{ e }}</span> }
      </div>

      <div class="campo">
        <label for="complemento">Complemento (opcional)</label>
        <input pInputText id="complemento" formControlName="complemento" />
        @if (erro('complemento'); as e) { <span class="erro">{{ e }}</span> }
      </div>

      <div class="campo">
        <label for="bairro">Bairro</label>
        <input pInputText id="bairro" formControlName="bairro" />
        @if (erro('bairro'); as e) { <span class="erro">{{ e }}</span> }
      </div>

      <div class="campo">
        <label for="cidade">Cidade</label>
        <input pInputText id="cidade" formControlName="cidade" />
        @if (erro('cidade'); as e) { <span class="erro">{{ e }}</span> }
      </div>

      <div class="campo">
        <label for="uf">UF</label>
        <p-select inputId="uf" formControlName="uf" [options]="ufs" optionLabel="label" optionValue="value"
                  placeholder="Selecione" [filter]="true" />
        @if (erro('uf'); as e) { <span class="erro">{{ e }}</span> }
      </div>

      @if (mostrarPrincipal()) {
        <div class="campo largo">
          <label for="principal">Endereço principal</label>
          <p-toggleswitch inputId="principal" formControlName="principal" />
        </div>
      }
    </form>
  `,
})
export class EnderecoFormComponent implements OnInit {
  readonly form = input.required<EnderecoForm>();
  readonly mostrarPrincipal = input(false);

  private readonly cepService = inject(CepService);
  private readonly destroyRef = inject(DestroyRef);
  readonly ufs = UFS;
  readonly consultando = signal(false);
  readonly avisoCep = signal<{ tipo: 'warn' | 'info'; texto: string } | null>(null);

  readonly erro = (campo: string) => mensagemErro((this.form() as FormGroup).get(campo));

  private iniciado = false;

  ngOnInit() {
    if (this.iniciado) return;
    this.iniciado = true;
    this.form().controls.cep.valueChanges
      .pipe(
        map((v) => (v ?? '').replace(/\D/g, '')),
        distinctUntilChanged(), // não repete a consulta para o mesmo CEP enquanto o usuário digita
        tap((d) => {
          if (d.length < 8) {
            this.consultando.set(false);
            this.avisoCep.set(null);
          }
        }),
        switchMap((d) => {
          if (d.length !== 8) return EMPTY;
          this.consultando.set(true);
          this.avisoCep.set(null);
          return this.cepService.buscar(d);
        }), // cancela consulta anterior sempre que o CEP mudar
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((r) => {
        this.consultando.set(false);
        if (r.status === 'ok') {
          this.form().patchValue({ logradouro: r.logradouro, bairro: r.bairro, cidade: r.cidade, uf: r.uf });
        } else if (r.status === 'nao-encontrado') {
          // mantém o que o usuário já digitou
          this.avisoCep.set({ tipo: 'warn', texto: 'CEP não encontrado. Confira o número ou preencha o endereço manualmente.' });
        } else {
          this.avisoCep.set({ tipo: 'info', texto: 'Não foi possível consultar o CEP agora. Preencha o endereço manualmente.' });
        }
      });
  }
}
