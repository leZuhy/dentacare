import { NgModule } from '@angular/core';
import { SharedModule } from '../shared/shared-module';
import { ClinicSettingsComponent } from './clinic-settings/clinic-settings.component';
import { MyProfileComponent } from './my-profile/my-profile.component';
import { MySettingsComponent } from './my-settings/my-settings.component';

/**
 * Account pages that all roles have: "My profile" (/admin/profile and /client/profile) and
 * "Settings" (/admin/settings and /client/settings).
 *
 * Why a small module and not SharedModule: AppModule also imports SharedModule, so everything in it
 * goes into the initial bundle; that is why only small parts are there (pipe, field error, header).
 * Only the admin and client parts need these pages: AdminModule and ClientModule import this module,
 * and the build puts it into a shared lazy chunk that loads only when needed.
 *
 * The module has no routes of its own: each part sets the route in its routing module.
 */
@NgModule({
  declarations: [MyProfileComponent, MySettingsComponent, ClinicSettingsComponent],
  imports: [SharedModule],
  exports: [MyProfileComponent, MySettingsComponent]
})
export class AccountModule {}
