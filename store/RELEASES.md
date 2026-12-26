# Julkaisut

App Store Connect: sovellus `6852210959`, iOS-versio `8ffa7534-30f9-4fce-9426-5001426d827d`,
Mac-versio `e8bb4924-4f99-42b9-b358-056a7f5876a2`. Tipit: `6852515103` (small, 1,99 €),
`6852515351` (medium, 4,99 €) ja `6852515383` (large, 9,99 €). Sivut: https://inetor.fi/nomansforest/ ja `privacy.html`.

| Pvm | Alusta | Versio | Build | Tila |
|---|---|---|---|---|
| 26.12.2026 | iPhone, iPad | 1.0 | 9 | Vain TestFlight. Käskytekstin lihavointi rikki, korvattu buildilla 10. |
| 26.12.2026 | iPhone, iPad | 1.0.1 | 10 | TestFlight. Kauppatiedot valmiina, ei vielä lähetetty tarkastukseen. |
| 26.12.2026 | iPhone, iPad, Mac | 1.0.2 | 11 | Vaikeampi Vastaisku, aseiden nimet kahdella kielellä, leirin aukio piilossa. Ensimmäinen Mac-paketti. Ei vielä tarkastukseen. |
| 26.12.2026 | iPhone, iPad, Mac | 1.0.3 | 12 | Neljä asua tipin kiitoksena, uusi tukisivu ja kauppakuva. Ei vielä tarkastukseen. |
| 26.12.2026 | iPhone, iPad, Mac | 1.0.4 | 13 | Kosketus: tapa valitaan reunasta ja yksi napautus on yksi käsky. Ei vielä tarkastukseen. |

## Uusi versio

1. `tools/iphone.sh --build N --version X --upload`. Sekä versio että build nousevat joka kerta. Mac: `tools/mac-store.sh` samoilla
   valinnoilla ja samalla numerolla.
2. `VERSION` tiedostoon `store/upload.mjs`. Kuvat uusiksi vain, jos näkymät muuttuivat: `store/pictures.py <kansio> --shoot`.
3. `node store/upload.mjs --live texts pictures build=N`. Ilman valintoja se näyttää vain, mitä puuttuu.
   Mac-versio: sama komento ja `--mac`.
4. `node store/upload.mjs --submit` lähettää tarkastukseen. Vain Teron luvalla.
5. Sivut: `rsync -az store/site/` palvelimelle `inetor.fi`-kansioon `nomansforest`. Ei koskaan `--delete`.

Ensimmäisen version jälkeen jokainen versio tarvitsee myös tekstin "What's New"; `upload.mjs` ei vielä vie sitä.
Tietosuojakysely (App Privacy) tehdään App Store Connectin verkkosivulla: "Data Not Collected".
