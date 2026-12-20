// Figuren-Mod – Immobilien-Server: ein platzierbarer Server (Serverschrank), der alle Immobilien-Schilder als Liste zeigt.
// Ansicht wählen (Alle, eine Stadt, eine Firma, "Ohne Inhaber"), zwei Reiter: "Im Besitz / im Verkauf" und "Verkauft / ehemalig".
// Die Firma kommt automatisch aus der Beschreibung des Schilds ("Inhaber: BN Invest AG").
// Geprüft gegen 7 Days to Die V 1.4 (b8): Block.GetActivationText, GetBlockActivationCommands, OnBlockActivated,
// XUiController, XUiC_SimpleButton (Text, OnPressed).
using System;
using System.Collections.Generic;
using System.Linq;
using Figuren.Kern;
using Figuren.Spiel;

/// <summary>Immobilien-Server. Ohne Namespace: "Class=Immobilienserver, Figuren" wird als BlockImmobilienserver gesucht.</summary>
public class BlockImmobilienserver : Block
{
    static readonly BlockActivationCommand[] Befehl = { new BlockActivationCommand("immo_liste", "search", true, false) };

    public override string GetActivationText(WorldBase _world, BlockValue _blockValue, int _clrIdx, Vector3i _blockPos, EntityAlive _entityFocusing)
    {
        return "[E] Immobilien-Server öffnen";
    }

    public override bool HasBlockActivationCommands(WorldBase _world, BlockValue _blockValue, int _clrIdx, Vector3i _blockPos, EntityAlive _entityFocusing)
    {
        return true;
    }

    public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase _world, BlockValue _blockValue, int _clrIdx, Vector3i _blockPos, EntityAlive _entityFocusing)
    {
        return Befehl;
    }

    public override bool OnBlockActivated(string _commandName, WorldBase _world, int _cIdx, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
    {
        return XUiC_FigImmoListe.Oeffnen(_player);
    }

    public override bool OnBlockActivated(WorldBase _world, int _clrIdx, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
    {
        return XUiC_FigImmoListe.Oeffnen(_player);
    }
}

/// <summary>Dashboard: Liste der Immobilien nach Stadt oder Firma, zwei Reiter, Seiten, Status per Knopf ändern.</summary>
public class XUiC_FigImmoListe : XUiController
{
    public static XUiC_FigImmoListe Instanz;
    public const string Gruppe = "figImmoListe";
    const int Zeilen = 8;

    static int filterIdx;
    static int tab;          // 0 = im Besitz / im Verkauf, 1 = verkauft
    static int seite;
    static int gewaehlt = -1; // Nr des gewählten Objekts

    readonly XUiC_SimpleButton[] knopf = new XUiC_SimpleButton[Zeilen];
    XUiC_SimpleButton btnTab0, btnTab1, btnStatus;
    readonly List<Immobilie> sicht = new List<Immobilie>();
    List<string> filterListe = new List<string>();
    string meldung = "";

    public static bool Oeffnen(EntityPlayerLocal spieler)
    {
        if (Instanz == null || FigurenMod.Stand == null) return false;
        return FigHilfe.Oeffnen(spieler, Gruppe);
    }

    public override void Init()
    {
        base.Init();
        Instanz = this;
        for (int k = 0; k < Zeilen; k++)
        {
            int zeile = k;
            knopf[k] = FigHilfe.Knopf(this, "btnLZ" + k, (s, m) => Waehlen(zeile));
        }
        btnTab0 = GetChildById("btnLTab0") as XUiC_SimpleButton;
        btnTab1 = GetChildById("btnLTab1") as XUiC_SimpleButton;
        btnStatus = GetChildById("btnLStatus") as XUiC_SimpleButton;
        FigHilfe.Knopf(this, "btnLTab0", (s, m) => { tab = 0; seite = 0; gewaehlt = -1; Neu(); });
        FigHilfe.Knopf(this, "btnLTab1", (s, m) => { tab = 1; seite = 0; gewaehlt = -1; Neu(); });
        FigHilfe.Knopf(this, "btnLFilterZurueck", (s, m) => Filter(-1));
        FigHilfe.Knopf(this, "btnLFilterVor", (s, m) => Filter(1));
        FigHilfe.Knopf(this, "btnLZurueck", (s, m) => { seite--; Neu(); });
        FigHilfe.Knopf(this, "btnLVor", (s, m) => { seite++; Neu(); });
        FigHilfe.Knopf(this, "btnLStatus", (s, m) => StatusAendern());
        FigHilfe.Knopf(this, "btnLSchliessen", (s, m) => xui.playerUI.windowManager.CloseIfOpen(Gruppe));
    }

    public override void OnOpen()
    {
        base.OnOpen();
        try { xui.playerUI.windowManager.CloseIfOpen("focusedBlockHealth"); } catch { }
        meldung = "";
        // Inhaber aller Schilder neu einlesen, falls in der Zwischenzeit etwas geändert wurde
        var st = FigurenMod.Stand;
        if (st != null)
        {
            bool ge = false;
            foreach (var i in st.Immobilien.ToList()) if (Immo.Auswerten(i)) ge = true;
            if (ge) FigurenMod.Speichern();
        }
        Neu();
    }

    // ---------- Ansicht ----------

    /// <summary>Wählbare Ansichten: Alle, Städte, Firmen (die auf den Schildern als Inhaber stehen), Ohne Inhaber.</summary>
    List<string> FilterAufbauen()
    {
        var l = new List<string> { "Alle Objekte" };
        foreach (var s in Rollen.Staedte) l.Add("Stadt: " + s);
        var firmen = new List<string>();
        foreach (var i in Immo.Alle())
        {
            if (i.Anbieter.Length > 0) firmen.Add(i.Anbieter);
            if (i.Inhaber.Length > 0) firmen.Add(i.Inhaber);
        }
        foreach (var f in firmen.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(w => w, StringComparer.OrdinalIgnoreCase)) l.Add("Firma: " + f);
        l.Add("Ohne Inhaber");
        return l;
    }

    bool Passt(Immobilie i, string filter)
    {
        if (filter.StartsWith("Stadt: ")) return string.Equals(i.Stadt, filter.Substring(7), StringComparison.OrdinalIgnoreCase);
        if (filter.StartsWith("Firma: "))
        {
            string f = filter.Substring(7);
            return string.Equals(i.Anbieter, f, StringComparison.OrdinalIgnoreCase) || string.Equals(i.Inhaber, f, StringComparison.OrdinalIgnoreCase);
        }
        if (filter == "Ohne Inhaber") return i.Inhaber.Length == 0 && i.Anbieter.Length == 0;
        return true;
    }

    void Aufbauen()
    {
        filterListe = FilterAufbauen();
        filterIdx = FigHilfe.Blaettern(filterIdx, filterListe.Count);
        string filter = filterListe[filterIdx];
        sicht.Clear();
        foreach (var i in Immo.Alle())
        {
            if (!Passt(i, filter)) continue;
            bool verkauft = i.Status == 2;
            if ((tab == 1) == verkauft) sicht.Add(i);
        }
        int seiten = Math.Max(1, (sicht.Count + Zeilen - 1) / Zeilen);
        seite = FigHilfe.Blaettern(seite, seiten);
    }

    int Anzahl(bool verkauft)
    {
        string filter = filterListe.Count > 0 ? filterListe[Math.Min(filterIdx, filterListe.Count - 1)] : "Alle Objekte";
        return Immo.Alle().Count(i => Passt(i, filter) && (i.Status == 2) == verkauft);
    }

    void Neu()
    {
        Aufbauen();
        if (btnTab0 != null) btnTab0.Text = (tab == 0 ? "> " : "") + "Im Besitz / im Verkauf (" + Anzahl(false) + ")";
        if (btnTab1 != null) btnTab1.Text = (tab == 1 ? "> " : "") + "Verkauft / ehemalig (" + Anzahl(true) + ")";
        for (int k = 0; k < Zeilen; k++)
        {
            if (knopf[k] == null) continue;
            int idx = seite * Zeilen + k;
            if (idx < sicht.Count)
            {
                var i = sicht[idx];
                knopf[k].Text = (i.Nr == gewaehlt ? "> " : "") + Immo.Zeile(i);
            }
            else knopf[k].Text = " ";
        }
        var g = Gewaehlt();
        if (btnStatus != null)
            btnStatus.Text = g == null ? "Objekt in der Liste wählen" : (g.Status == 2 ? "Wieder aktiv setzen (zu verkaufen)" : "Als verkauft markieren");
        RefreshBindings(true);
    }

    Immobilie Gewaehlt() { return gewaehlt < 0 ? null : Immo.Alle().FirstOrDefault(i => i.Nr == gewaehlt); }

    void Waehlen(int zeile)
    {
        int idx = seite * Zeilen + zeile;
        if (idx >= 0 && idx < sicht.Count) gewaehlt = sicht[idx].Nr;
        meldung = "";
        Neu();
    }

    void Filter(int d)
    {
        filterIdx = FigHilfe.Blaettern(filterIdx + d, Math.Max(1, filterListe.Count));
        seite = 0;
        gewaehlt = -1;
        meldung = "";
        Neu();
    }

    void StatusAendern()
    {
        var g = Gewaehlt();
        if (g == null) { meldung = "Erst ein Objekt in der Liste anklicken."; Neu(); return; }
        g.Status = g.Status == 2 ? 0 : 2;
        Immo.Auswerten(g);
        Immo.SchildSchreiben(g);
        FigurenMod.Speichern();
        meldung = g.Status == 2
            ? "Objekt " + g.Nr + " ist jetzt verkauft (Reiter \"Verkauft\"). Das Schild zeigt VERKAUFT."
            : "Objekt " + g.Nr + " ist wieder im Verkauf (Reiter \"Im Besitz\"). Das Schild zeigt den Preis.";
        gewaehlt = -1;
        Neu();
    }

    // ---------- Anzeige ----------

    string Summe()
    {
        long gesamt = 0;
        foreach (var i in sicht) gesamt += i.Preis;
        string was = tab == 0 ? "im Besitz / im Verkauf" : "verkauft";
        return sicht.Count + " Objekte " + was + ", Gesamtwert " + Immo.Dukes((int)Math.Min(int.MaxValue, gesamt));
    }

    string Detail()
    {
        var g = Gewaehlt();
        if (g == null) return meldung.Length > 0 ? meldung : "Objekt anklicken, um Einzelheiten zu sehen.";
        string t = "Objekt " + g.Nr + ": " + (g.Name.Length > 0 ? g.Name : Immo.ArtVon(g.Typ).Name) + ", " + Immo.ArtVon(g.Typ).Name + ", " + g.Stadt
                   + ", Lage " + g.X + " / " + g.Y + " / " + g.Z
                   + "\nPreis " + Immo.Dukes(g.Preis) + ", " + (g.Gesaeubert ? "gesäubert" : "noch nicht gesäubert")
                   + ", Anbieter: " + (g.Anbieter.Length > 0 ? g.Anbieter : "-")
                   + (g.Status == 2 ? ", Inhaber jetzt: " + (g.Inhaber.Length > 0 ? g.Inhaber : "-") : "");
        if (meldung.Length > 0) t += "\n" + meldung;
        return t;
    }

    public override bool GetBindingValue(ref string _value, string _bindingName)
    {
        switch (_bindingName)
        {
            case "listefilter": _value = filterListe.Count == 0 ? "" : filterListe[Math.Min(filterIdx, filterListe.Count - 1)]; return true;
            case "listesumme": _value = Summe(); return true;
            case "listeseite":
                {
                    int seiten = Math.Max(1, (sicht.Count + Zeilen - 1) / Zeilen);
                    _value = "Seite " + (seite + 1) + " von " + seiten;
                    return true;
                }
            case "listedetail": _value = Detail(); return true;
        }
        return base.GetBindingValue(ref _value, _bindingName);
    }
}
