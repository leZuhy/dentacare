import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { ClientLayoutComponent } from './client-layout/client-layout.component';
import { ClientHomeComponent } from './client-home/client-home.component';
import { MyProfileComponent } from '../account/my-profile/my-profile.component';
import { MySettingsComponent } from '../account/my-settings/my-settings.component';
import { MyAppointmentsComponent } from './appointments/my-appointments/my-appointments.component';
import { MyAppointmentDetailsComponent } from './appointments/my-appointment-details/my-appointment-details.component';
import { StripeReturnComponent } from './appointments/stripe-return/stripe-return.component';
import { DentistScheduleComponent } from './schedule/dentist-schedule/dentist-schedule.component';
import { MyRatingsComponent } from './ratings/my-ratings/my-ratings.component';
import { MyInvoicesComponent } from './invoices/my-invoices/my-invoices.component';
import { PatientDashboardComponent } from './dashboard/patient-dashboard/patient-dashboard.component';
import { myAuthData, myAuthGuard } from '../../core/guards/my-auth-guard';
import { clientHomeRedirectGuard } from './client-home-redirect.guard';

// Rute ispod /client (guard u app-routing-module.ts: bilo koji prijavljeni korisnik)
const routes: Routes = [
  {
    path: '',
    component: ClientLayoutComponent,
    children: [
      // default → /client (pacijent ide na dashboard, stomatolog na "Moj raspored")
      {
        path: '',
        component: ClientHomeComponent,
        pathMatch: 'full',
        canActivate: [clientHomeRedirectGuard]
      },
      // dashboard pacijenta – samo pacijent
      {
        path: 'dashboard',
        component: PatientDashboardComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      // ista stranica kao /admin/profile (deklarisana u AccountModule)
      { path: 'profile', component: MyProfileComponent },
      // tema i jezik – sve uloge (ista stranica kao /admin/settings)
      { path: 'settings', component: MySettingsComponent },
      // "Moji termini" – samo pacijent (admin i stomatolog idu na svoju početnu rutu)
      {
        path: 'appointments',
        component: MyAppointmentsComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      {
        path: 'appointments/:id',
        component: MyAppointmentDetailsComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      // Stripe sends the browser back here after a card payment (?session_id=...);
      // must match Stripe:SuccessUrl in the backend appsettings
      {
        path: 'appointments/:id/stripe-return',
        component: StripeReturnComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      // "Moji računi" – samo pacijent (?status=&page=&pageSize=)
      {
        path: 'invoices',
        component: MyInvoicesComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      // "Moj raspored" – samo stomatolog (?date=yyyy-MM-dd, bez date = danas)
      {
        path: 'schedule',
        component: DentistScheduleComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requireDentist: true })
      },
      // "Moje ocjene" – samo stomatolog (?page=&pageSize=)
      {
        path: 'ratings',
        component: MyRatingsComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requireDentist: true })
      },
    ]
  }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class ClientRoutingModule { }
