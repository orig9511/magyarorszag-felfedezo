import { Component, ChangeDetectionStrategy } from "@angular/core";
import { RouterOutlet } from "@angular/router";
import { ConsentBannerComponent } from "./shared/privacy/consent-banner.component";

@Component({
    selector: "app-root",
    imports: [RouterOutlet, ConsentBannerComponent],
    changeDetection: ChangeDetectionStrategy.Eager,
    template: `<router-outlet></router-outlet><app-consent-banner />`
})
export class AppComponent {}
