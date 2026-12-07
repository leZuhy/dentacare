import { NgModule } from '@angular/core';

import { PublicRoutingModule } from './public-routing-module';
import { PublicLayoutComponent } from './public-layout/public-layout.component';
import { LandingComponent } from './landing/landing.component';
import { SharedModule } from '../shared/shared-module';
import { ConverterComponent } from './converter/converter.component';
import { PublicServicesComponent } from './services/public-services.component';
import { PublicDentistsComponent } from './dentists/public-dentists.component';
import { BookingComponent } from './booking/booking.component';
import { DentistRatingsDialogComponent } from './dentists/dentist-ratings-dialog/dentist-ratings-dialog.component';

@NgModule({
  declarations: [
    PublicLayoutComponent,
    LandingComponent,
    ConverterComponent,
    PublicServicesComponent,
    PublicDentistsComponent,
    BookingComponent,
    DentistRatingsDialogComponent,
  ],
  imports: [SharedModule, PublicRoutingModule],
})
export class PublicModule {}
