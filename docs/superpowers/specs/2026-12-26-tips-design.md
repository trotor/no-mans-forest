# Vaihe 4: tipit, omat miehet ja tekijätiedot (26.12.2026)

Pohjana `2026-12-25-touch-ui-tips-design.md` §11 (hyväksytty suunta). Käyttäjä 26.12.2026: "Jatka vain ja seuraava työn alle".
Ostokoodin malli on Rallipelin `Kauppa.swift` ja `Kauppa.cs`.

## 1. Tukisivu

- "Tue peliä" on aloitussivulla vain paketeissa, joissa on kauppa (vientiasetuksen tunnus `shop`): iPhone ja iPad, myöhemmin Mac App
  Store. Asetukset ja se ovat rinnakkain, jotta viisi nappia mahtuu puhelimeen.
- Kolme kertaostoa: `fi.inetor.nomansforest.tip.small`, `.medium` ja `.large`. Hinta tulee aina kaupasta. Annettu tippi näkyy annettuna.
- Sivu sanoo suoraan, että koko peli on ilmainen eikä tippi anna etua taistelussa.
- Tieto tipistä tulee aina Applelta (`Transaction.currentEntitlements`, toimii ilman verkkoa); peli ei tallenna sitä. "Palauta ostot" on
  sivulla aina.
- Yksi maininta pelaajan ensimmäisen voiton raportissa, ei muita pyyntöjä.

## 2. Kiitos mistä tahansa tipistä

- Aloitussivulla merkki "Tukija" ja tukisivulla "Omat miehet": jokaiselle nimi ja jokin kahdeksasta kasvosta.
- **Nimi on vain näyttönimi** (`UnitNames.Shown`): simulaatio, tallennukset, kampanja ja `StateHash` käyttävät alkuperäistä. Arvo säilyy: "Alik.
  Korpela" on "Alik. Väinölä". Enintään 14 merkkiä. Taistelukäskyissä ja tavoitteissa miehillä on alkuperäiset nimet, ja sivu kertoo sen.
- Valinnat ovat asetuksissa (`GameSettings.Men`). Ne näkyvät, vaikka kauppa ei vastaisi; muuttaa niitä voi vain tukija.

## 3. Tekijätiedot

Asetusten lopussa "Tekijät ja lisenssit": kartat (OpenStreetMap ODbL, ASTER GDEM, Copernicus, ESA WorldCover), laukausten äänet (CC0), oma
koodi ja kuvat, sekä Godotin, .NETin ja YamlDotNetin lisenssit kokonaan. Godotin tekstit tulevat moottorilta itseltään.

## 4. Näppäimistö

Kun puhelimen näppäimistö on auki, `Sheet` jättää sen alle jäävän osan käyttämättä ja piilottaa otsikon ja alanapit, jotta kenttä näkyy.
Koskee myös haastekoodia.

## 5. Kaupan valmistelu (tämän jälkeen, käyttäjän luvalla)

Ostojen luominen App Store Connectiin, tietosuojasivu, ikäraja, kauppatekstit ja kuvat, Mac App Store -paketti, tarkastukseen lähetys.

## 6. Mac App Store

`tools/mac-store.sh` tekee paketin Rallipelin mallin mukaan: Godotin vienti asetuksella "macOS store" (`shop` päällä), tehtävät ohjelman
`Resources`-kansioon, tippikirjasto (`Shop.swift`) molemmille suorittimille `Frameworks`-kansioon, `createdump` pois ja allekirjoitus
oikeuksilla `src/Nmf.Shop/mac.entitlements`. Hiekkalaatikossa peli ei saa lukea mitään itsensä ulkopuolelta, joten sisältö haetaan ensin
ohjelman omista tiedostoista (`ContentLocator`). `--trial` tekee saman ohjelman tällä Macilla ajettavaksi. Tipit ovat samat tuotteet kuin
puhelimessa, ja yhdessä laitteessa annettu tippi näkyy muissakin.

## 7. Asut (26.12.2026)

Käyttäjä: "Kauppaan pitänee tehdä osto ja näyttää mitä sillä saa auki. Eli esim jotaik uusia vaatteita joukoille?" ja ehdotukseen "Jes.
Tehdään näin".

- Neljä asua omille miehille: kesäasu (kenttälakki), lumipuku, talviasu (manttelitakki ja karvalakki) ja maastoasu (laikut ja oksat
  kypärässä). Harmaa on kaikilla. **Mikä tahansa tippi avaa ne kaikki**; tipin koko on vain tuen määrä.
- **Vain silmälle**, kuten nimet: simulaatio ja `StateHash` eivät tiedä asusta, eikä lumipuku piilota ketään. Mikään asu ei ole vihollisen
  ruskea (testi `test_every_outfit_differs_from_the_grey_and_from_the_enemy`).
- Tukisivu näyttää, mitä tipillä saa: kolme miestä valitussa asussa ja nappi jokaiselle asulle. Asuja voi katsella ennen tippiä; käyttöön
  ne tulevat tipillä (`Outfits.MayWear`), ja katseltavana oleva puetaan heti, kun tippi on annettu. Hinnat näkyvät puhelimessa rullaamatta.
- Valinta on asetuksissa (`GameSettings.Outfit`) ja tulee voimaan seuraavassa taistelussa. Vartalokuvat tekee `tools/art/soldiers.py`
  (`OUTFITS`, `STYLES`): `content/core/art/soldiers/<asu>.png` ja esittelykuva `outfits.png`.
- Kauppakuvissa on yksi kuva asuista. Siinä sanotaan, että ne saa tipin kiitoksena, eikä hintoja näy.
- Kuviin ja kokeiluun projektista: `--outfit=<asu>` ja `--shop=all`.
