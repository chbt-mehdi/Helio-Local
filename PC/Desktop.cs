using System.Windows;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

partial class Dashboard{
    bool compact;
    WindowState before;
    Rect position;
    void ToggleMini(){
        if(qr!=null){qr.Activate();return;}
        if(!compact){
            before=WindowState;
            position=RestoreBounds;
            WindowState=WindowState.Normal;
            MinWidth=360;MinHeight=400;
            Width=398;Height=492;
            var screen=SystemParameters.WorkArea;
            Left=Math.Max(screen.Left,screen.Right-Width-22);
            Top=Math.Max(screen.Top,screen.Bottom-Height-22);
            Topmost=false;
        }else{
            Topmost=false;
            MinWidth=780;MinHeight=560;
            if(!position.IsEmpty && position.Width>=780){
                Left=position.Left;Top=position.Top;Width=position.Width;Height=position.Height;
            }else {Width=1200;Height=860;Left=Top=20;}
            WindowState=before;
        }
        compact=!compact;
        Post(new {kind="mini",compact});
    }
    void Archive(){
        if(state.Rows.Count==0){Tell("Aucune mesure à sauvegarder.");return;}
        var dlg=new SaveFileDialog{Title="Copie chiffrée pour ce compte Windows • choisir un dossier local",Filter="Sauvegarde Helio (*.helio)|*.helio",FileName="Helio-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".helio",DefaultExt=".helio",OverwritePrompt=true};
        if(dlg.ShowDialog(this)!=true)return;
        if(!dlg.FileName.EndsWith(".helio",StringComparison.OrdinalIgnoreCase)){Tell("Extension .helio requise.");return;}
        Store(dlg.FileName,JsonSerializer.SerializeToUtf8Bytes(state));
        Tell("Sauvegarde chiffrée créée pour ce compte Windows.");
    }
    void Recover(){
        var dlg=new OpenFileDialog{Title="Ouvrir une sauvegarde de ce compte Windows",Filter="Sauvegarde Helio (*.helio)|*.helio"};
        if(dlg.ShowDialog(this)!=true)return;
        try{
            var old=JsonSerializer.Deserialize<State>(Load(dlg.FileName));
            if(old?.Rows==null || old.Rows.Any(r=>r==null||string.IsNullOrEmpty(r.Kind)||r.Time<0||r.Time>253402214399000L||!double.IsFinite(r.Value)))throw new InvalidDataException();
            var count=Protocol.Merge(old.Rows,state.Rows).Count-state.Rows.Count;
            if(count<=0){Tell("Toutes les entrées de cette copie sont déjà présentes.");return;}
            if(MessageBox.Show(this,$"Ajouter jusqu’à {count:N0} entrées manquantes ? Les mesures actuelles sont prioritaires. L’association du téléphone restera inchangée.","Restaurer l’historique",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            var result=new State(old.Sync>state.Sync?old.Sync:state.Sync,Protocol.Merge(old.Rows,state.Rows));
            Store(db,JsonSerializer.SerializeToUtf8Bytes(result));
            state=result;Render();Tell("Restauration terminée • historique fusionné.");
        }catch{Tell("Restauration impossible. Vérifie le fichier et le compte Windows utilisé.");}
    }
}
