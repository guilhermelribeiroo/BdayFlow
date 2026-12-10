import { AbstractControl, FormControl, FormGroup, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { Genero } from '../models/api.models';

/** Data de nascimento: não pode ser futura. */
export const dataNaoFutura: ValidatorFn = (c: AbstractControl): ValidationErrors | null => {
  const v = c.value as Date | null;
  if (!v) return null;
  const hoje = new Date();
  hoje.setHours(23, 59, 59, 999);
  return v.getTime() > hoje.getTime() ? { dataFutura: true } : null;
};

/** Data de nascimento: idade mínima. */
export const idadeMinima =
  (anos: number): ValidatorFn =>
  (c) => {
    const v = c.value as Date | null;
    if (!v) return null;
    const limite = new Date();
    limite.setHours(0, 0, 0, 0);
    limite.setFullYear(limite.getFullYear() - anos);
    return v.getTime() > limite.getTime() ? { idadeMinima: { anos } } : null;
  };

export const somenteDigitosValidator: ValidatorFn = (c) =>
  !c.value || /^\d+$/.test(c.value) ? null : { somenteDigitos: true };

export const naoSomenteEspacosValidator: ValidatorFn = (c) =>
  typeof c.value !== 'string' || c.value.trim().length > 0 ? null : { somenteEspacos: true };

export const cepValidator: ValidatorFn = (c) =>
  !c.value || /^\d{8}$/.test(c.value) ? null : { cep: true };

export function criarFormDadosPessoais() {
  return new FormGroup({
    nome: new FormControl('', {
      nonNullable: true, validators: [Validators.required, naoSomenteEspacosValidator, Validators.maxLength(100)],
    }),
    sobrenome: new FormControl('', {
      nonNullable: true, validators: [Validators.required, naoSomenteEspacosValidator, Validators.maxLength(100)],
    }),
    email: new FormControl('', {
      nonNullable: true, validators: [Validators.required, naoSomenteEspacosValidator, Validators.email, Validators.maxLength(254)],
    }),
    genero: new FormControl<Genero | null>(null, Validators.required),
    dataNascimento: new FormControl<Date | null>(null, [Validators.required, dataNaoFutura, idadeMinima(16)]),
  });
}

export function criarFormEndereco() {
  return new FormGroup({
    cep: new FormControl('', { nonNullable: true, validators: [Validators.required, cepValidator] }),
    logradouro: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(150)] }),
    numero: new FormControl('', { nonNullable: true, validators: [Validators.required, somenteDigitosValidator, Validators.maxLength(10)] }),
    complemento: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(100)] }),
    bairro: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] }),
    cidade: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] }),
    uf: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    principal: new FormControl(true, { nonNullable: true }),
  });
}

const MENSAGENS: Record<string, (e: any) => string> = {
  required: () => 'Campo obrigatório.',
  email: () => 'Informe um e-mail válido.',
  maxlength: (e) => `Máximo de ${e.requiredLength} caracteres.`,
  dataFutura: () => 'A data não pode ser futura.',
  idadeMinima: (e) => `É necessário ter ao menos ${e.anos} anos.`,
  somenteDigitos: () => 'Use apenas dígitos.',
  somenteEspacos: () => 'Não pode conter apenas espaços.',
  cep: () => 'CEP inválido. Informe 8 dígitos.',
  servidor: (e) => e,
};

/** Primeira mensagem de erro do controle, ou null se não houver / ainda não foi tocado. */
export function mensagemErro(c: AbstractControl | null): string | null {
  if (!c || !c.errors || !(c.touched || c.dirty)) return null;
  const chave = Object.keys(c.errors)[0];
  return MENSAGENS[chave]?.(c.errors[chave]) ?? 'Valor inválido.';
}
