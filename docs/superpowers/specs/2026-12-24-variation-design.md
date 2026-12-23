# Vaihtelu: jokainen peli erilainen

Käyttäjä 24.12.2026: "Tee pelistä vähemmän deterministinen. Paranna peliä ja grafiikoita." Päätökset tein itse.

Tähän asti jokainen tehtävä alkoi siemenellä 1942 ja viholliset samoista paikoista: etsintäpartio oli hylyllä joka
kerta ajassa 6:37, ja toisella yrityksellä pelaaja tiesi kaiken.

## Päätökset

1. **Siemen arvotaan** joka käynnistyksellä. `--seed=<n>` määrää sen; esittelyt ja kuvakaappaukset käyttävät siementä
   1942, jotta kuvat ovat vertailukelpoisia.
2. **Simulaatio pysyy toistettavana**: sama siemen ja samat käskyt antavat saman pelin. Pelaaja ei huomaa sitä, mutta
   testit, mittarit ja tallennus nojaavat siihen.
3. **Tehtävä vaihtelee** oman `variation:`-osionsa mukaan. Se arvotaan ennen kuin simulaatio alkaa
   (`MissionVariation.Roll`), ja tuloksena on tavallinen `MissionSpec`. Ilman osiota tehtävä ei muutu.
   - `skills`: vihollisten hermo, ampumataito ja kokemus ± näin paljon, moraali ± 5 × (pelaajan miehiin ei kosketa)
   - `foxholes`: tämän ryhmän miehet arvotaan kartan poteroihin
   - `squads.<ryhmä>`: `spots` (ryhmän ensimmäisen miehen paikka jokin näistä, muut samassa muodossa), `scatter_m`
     (jokainen siirtyy enintään näin paljon) ja `men: [min, max]` (vahvuus, ei ristiin käskyn kanssa; johtaja ja esineen kantaja ovat aina mukana)
   - `places.<paikka>`: jokin näistä pisteistä; esineet (`props`) ja eksyneet miehet siirtyvät mukana
   - `delays.<tapahtuma>`: `after_s` väliltä `[min, max]`
4. Miehet eivät koskaan ala kivestä tai toistensa päältä: lähin vapaa kulkukelpoinen ruutu, johon pääsee.
5. Käskypaperi ei paljasta arvottua: se puhuu alueesta, ei pisteestä.
6. Mittarit mittaavat perustehtävää kuten ennen; `--vary` ottaa vaihtelun mukaan.

## Testit

Sama siemen → sama arvonta. Eri siemenet → eri paikat, vahvuudet ja ajat. Pelaajan miehet ennallaan. Johtaja ja
käskyt aina mukana. Kaikki kulkukelpoisilla ruuduilla, eri ruuduissa. Hylky, lentäjä ja kone siirtyvät yhdessä ja
pysyvät etsintäalueella. Tuntematon ryhmä, paikka tai tapahtuma on sisältövirhe.
