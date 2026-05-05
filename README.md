# MUD Textové RPG (Hradní žalář)

Textová RPG hra pro více hráčů v C# (klient-server).

---

## Spuštění hry

### Krok 1 – Otevření projektu
- Otevřete soubor `PvGame.sln` ve Visual Studiu.

### Krok 2 – Spuštění serveru
- V Průzkumníku řešení klikněte pravým tlačítkem na projekt **PvServer**.
- Zvolte **Ladit** → **Spustit novou instanci**.
- Otevře se konzole serveru – nechte ji běžet.

### Krok 3 – Spuštění klienta
- Pravým tlačítkem na projekt **PvClient**.
- Zvolte **Ladit** → **Spustit novou instanci**.
- Otevře se konzole klienta – zadejte jméno a hrajte.

### Krok 4 – Více hráčů (volitelné)
- Opakujte Krok 3 pro každého dalšího hráče.

---

## Připojení z jiného počítače přes PuTTY (stejná Wi-Fi)

### Krok 1 – Zjistěte IP adresu serveru
- Na počítači, kde běží server, otevřete příkazový řádek a zadejte `ipconfig`.
- Najděte položku **IPv4 Address** (např. `192.168.1.42`).

### Krok 2 – Otevřete PuTTY na druhém počítači
- Spusťte PuTTY.
- Do pole **Host Name** zadejte IP adresu serveru (např. `192.168.1.42`).
- Do pole **Port** zadejte `5000`.
- Typ připojení nastavte na **Raw** (ne SSH).
- Klikněte na **Open**.

## Poznámky
- Nastavení sítě: `client_config.json` a `server_config.json`
