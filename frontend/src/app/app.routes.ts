import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'usuarios' },
  {
    path: 'usuarios',
    loadComponent: () => import('./features/usuarios/usuarios-list.component').then((m) => m.UsuariosListComponent),
    title: 'Usuários',
  },
  {
    path: 'usuarios/novo',
    loadComponent: () => import('./features/usuarios/usuario-form.component').then((m) => m.UsuarioFormComponent),
    title: 'Novo usuário',
  },
  {
    path: 'usuarios/:id/editar',
    loadComponent: () => import('./features/usuarios/usuario-form.component').then((m) => m.UsuarioFormComponent),
    title: 'Editar usuário',
  },
  {
    path: 'notificacoes',
    loadComponent: () => import('./features/notificacoes/notificacoes-list.component').then((m) => m.NotificacoesListComponent),
    title: 'Notificações',
  },
  { path: '**', redirectTo: 'usuarios' },
];
