import { Component, input, ChangeDetectionStrategy } from '@angular/core';
import { FormGroup, ReactiveFormsModule } from '@angular/forms';
import { DatePicker } from 'primeng/datepicker';
import { InputText } from 'primeng/inputtext';
import { Select } from 'primeng/select';
import { GENEROS } from '../../core/utils/constantes';
import { criarFormDadosPessoais, mensagemErro } from '../../core/utils/validators';

type DadosPessoaisForm = ReturnType<typeof criarFormDadosPessoais>;

@Component({
  selector: 'app-usuario-dados-pessoais',
  imports: [ReactiveFormsModule, DatePicker, InputText, Select],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <form [formGroup]="form()" class="grade-form" style="margin-top: 1.25rem" (submit)="$event.preventDefault()">
      <div class="campo">
        <label for="nome">Nome</label>
        <input pInputText id="nome" formControlName="nome" autocomplete="given-name" />
        @if (erro('nome'); as e) { <span class="erro">{{ e }}</span> }
      </div>
      <div class="campo">
        <label for="sobrenome">Sobrenome</label>
        <input pInputText id="sobrenome" formControlName="sobrenome" autocomplete="family-name" />
        @if (erro('sobrenome'); as e) { <span class="erro">{{ e }}</span> }
      </div>
      <div class="campo largo">
        <label for="email">E-mail</label>
        <input pInputText id="email" type="email" formControlName="email" autocomplete="email" />
        @if (erro('email'); as e) { <span class="erro">{{ e }}</span> }
      </div>
      <div class="campo">
        <label for="genero">Gênero</label>
        <p-select inputId="genero" formControlName="genero" [options]="generos" optionLabel="label"
                  optionValue="value" placeholder="Selecione" />
        @if (erro('genero'); as e) { <span class="erro">{{ e }}</span> }
      </div>
      <div class="campo">
        <label for="dataNascimento">Data de nascimento</label>
        <p-datepicker inputId="dataNascimento" formControlName="dataNascimento" dateFormat="dd/mm/yy"
                      [maxDate]="hoje" [showIcon]="true" [showButtonBar]="true" placeholder="dd/mm/aaaa" />
        @if (erro('dataNascimento'); as e) { <span class="erro">{{ e }}</span> }
      </div>
    </form>
  `,
})
export class UsuarioDadosPessoaisComponent {
  readonly form = input.required<DadosPessoaisForm>();
  readonly generos = GENEROS;
  readonly hoje = new Date();

  readonly erro = (campo: string) => mensagemErro(this.form().get(campo));
}
