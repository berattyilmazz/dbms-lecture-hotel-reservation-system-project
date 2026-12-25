using System.Data;
using System.Globalization;
using System.Text;

namespace HotelReservation;

internal abstract class DirectoryPage : DeskForm
{
    private RoundedButton searchTab = null!, addTab = null!, save = null!, clear = null!;
    private DataGridView directory = null!;
    private string addName = "";
    private Action? restoreDraft;
    protected DataRowView? EditingRow { get; private set; }
    protected abstract Action CaptureDraft();
    protected abstract void FillEditor(DataRowView row);
    protected abstract void ClearInputs();

    protected void DirectoryTabs(string search, string add)
    {
        addName = add;
        searchTab = ActionButton(search, (_,_) => ToList(), true, true);
        addTab = ActionButton(add, (_,_) => {
            if (EditingRow != null) return;
            Switch(true);
        }, UserSession.CanInsert);
        Group(-1,2,130,38,false,searchTab,addTab);
    }

    private void Switch(bool editor)
    {
        HotelTheme.StyleButton(searchTab,!editor);
        HotelTheme.StyleButton(addTab,editor);
        addTab.Enabled = EditingRow != null || UserSession.CanInsert;
        Ui.Write(addTab, EditingRow == null ? addName : addName=="Add room" ? "Edit room" : "Edit customer");
        Ui.Write(save, EditingRow != null ? "Update" : addName);
        Ui.Write(clear, EditingRow != null ? "Cancel" : "Clear");
        save.Enabled = EditingRow != null ? UserSession.CanUpdate : UserSession.CanInsert;
        ShowTab(editor ? 1 : 0);
    }

    protected void ToList()
    {
        EditingRow=null;
        restoreDraft?.Invoke();
        restoreDraft=null;
        Switch(false);
    }

    protected void EditorActions(DataGridView grid, EventHandler add, EventHandler update)
    {
        directory=grid;
        save=ActionButton(addName,(sender,e)=>{
            if (EditingRow == null) add(sender,e); else update(sender,e);
        },UserSession.CanInsert,true);
        clear=ActionButton("Clear",(_,_)=>{
            if (EditingRow != null) ToList(); else ClearInputs();
        });
        Buttons(1,save,clear);
        directory.CellDoubleClick+=(_,e)=>{ if(e.RowIndex>=0 && UserSession.CanUpdate) Edit(); };
    }

    protected RoundedButton EditButton() => ActionButton("Edit",(_,_)=>Edit(),UserSession.CanUpdate,true);
    private void Edit()
    {
        if (!UserSession.CanUpdate || EditingRow != null) return;
        if (directory.SelectedRows.Count==0 || directory.SelectedRows[0].DataBoundItem is not DataRowView row)
        {
            HotelNotice.Warning(this,"Select a record to edit.");
            return;
        }
        restoreDraft=CaptureDraft();
        EditingRow=row;
        FillEditor(row);
        Switch(true);
    }

    protected static string Fold(string text)
    {
        string value=text.Replace('ı','i').Replace('İ','I').Normalize(NormalizationForm.FormD);
        return new string(value.Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)
            .Select(char.ToLowerInvariant).ToArray());
    }

    protected static string[] Terms(TextBox box) =>
        Fold(box.Text).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);

    protected static void SearchKeys(TextBox input, Action reset)
    {
        input.KeyDown+=(_,e)=>{
            if(e.KeyCode==Keys.Escape) reset();
            if(e.KeyCode is Keys.Escape or Keys.Enter) e.SuppressKeyPress=true;
        };
    }
}
