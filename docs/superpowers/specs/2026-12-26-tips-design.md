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
