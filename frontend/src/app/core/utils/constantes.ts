import { Genero } from '../models/api.models';

export const GENEROS: { label: string; value: Genero }[] = [
  { label: 'Masculino', value: 'Masculino' },
  { label: 'Feminino', value: 'Feminino' },
  { label: 'Outro', value: 'Outro' },
  { label: 'Prefiro não informar', value: 'PrefiroNaoInformar' },
];

export const UFS = [
  'AC','AL','AP','AM','BA','CE','DF','ES','GO','MA','MT','MS','MG','PA','PB','PR','PE','PI',
  'RJ','RN','RS','RO','RR','SC','SP','SE','TO',
].map((uf) => ({ label: uf, value: uf }));

export const MESES = [
  'Janeiro','Fevereiro','Março','Abril','Maio','Junho','Julho','Agosto','Setembro','Outubro','Novembro','Dezembro',
].map((label, i) => ({ label, value: i + 1 }));

export const STATUS_NOTIFICACAO = [
  { label: 'Pendente', value: 'Pendente' },
  { label: 'Enviado', value: 'Enviado' },
  { label: 'Falha', value: 'Falha' },
] as const;

export const rotuloGenero = (g: Genero) => GENEROS.find((x) => x.value === g)?.label ?? g;
