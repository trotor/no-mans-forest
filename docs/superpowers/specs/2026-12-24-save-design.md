# Kesken jäävän tehtävän tallennus

Käyttäjä 23.12.2026: "Jatketaan ja parannellaan se". Tehtävä kestää 15–25 minuuttia, eikä sitä voinut jättää kesken.
Päätökset tein itse.

## Periaate

Simulaatio on deterministinen, joten tallennus ei ole tilan kopio vaan **pelaajan käskyt ja siemen**. Ladattaessa tehtävä
ajetaan alusta samoilla käskyillä samaan askeleeseen. Näin uusi simulaation tila ei koskaan unohdu tallennuksesta.

- Talteen menevät vain pelaajan puolen clientin antamat käskyt (myös Shift-jonon). Partiot, komentaja ja tapahtumat
  antavat omansa uudelleen itse; jos ne tallennettaisiin, ne menisivät kahteen kertaan.
- `StateHash` tallennetaan ja verrataan. Jos se ei täsmää (peli tai sisältö on muuttunut), tallennusta ei avata, ja
  valikko kertoo syyn. Väärää tilannetta ei koskaan näytetä.
- Clientin oma tila tallennetaan erikseen: Shift-jonot, valinta, nopeus ja kamera. Viestit, kampanjan kirjanpito ja sumu
  syntyvät ajossa uudelleen. Sumu lasketaan vain lopuksi.

## Pelaajalle

- **F5** tai pelivalikon *Tallenna*. Tallennuspaikkoja on yksi (`user://saved-mission.json`), ja uusi korvaa vanhan.
- Päävalikon ylin painike *Jatka tallennettua: tehtävä, aika*. Peli avautuu tauolla.
- Päättynyttä tehtävää ei voi tallentaa.
- **Kampanja:** tappiot jäävät. Kun kampanjatehtävä päättyy, sen tallennus poistetaan. Tallennus avautuu vain, jos joukkue
  on yhä sama kuin tallennettaessa (kokoonpanon muutos, täydennys tai uusi luku vanhentaa sen).
- Yksittäisen tehtävän tallennus jää, joten epäonnistumisen jälkeen voi palata siihen.
- Komentorivi tarkistuksiin: `--save-at=<s>` tallentaa ja sulkee pelin, `--resume` jatkaa tallennusta.

## Testit

- Jokainen `Order`-tyyppi säilyy JSON-muunnoksessa.
- Oikea tehtävä: tallennus ja jatko antavat saman tilan kuin keskeytymätön peli, myös jatkon jälkeen.
- Vielä toteutumaton käsky, Shift-jono ja valinta säilyvät.
- Muuttunut tiiviste, rikkinäinen tiedosto ja muuttunut joukkue hylätään.
