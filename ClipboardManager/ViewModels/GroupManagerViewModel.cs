using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClipboardManager.Models;
using ClipboardManager.Services;

namespace ClipboardManager.ViewModels;

/// <summary>
/// ViewModel for the Group Manager window.
/// </summary>
public partial class GroupManagerViewModel : ObservableObject
{
    private readonly GroupService _groupService;

    [ObservableProperty]
    private ObservableCollection<ClipGroup> _groups = new();

    [ObservableProperty]
    private ClipGroup? _selectedGroup;

    [ObservableProperty]
    private string _newGroupName = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public GroupManagerViewModel(GroupService groupService)
    {
        _groupService = groupService;
        LoadGroups();
    }

    [RelayCommand]
    private void LoadGroups()
    {
        try { Groups = new ObservableCollection<ClipGroup>(_groupService.GetAll()); }
        catch (Exception ex) { StatusMessage = ex.Message; LogService.Error(LocalizationManager.Instance["Op_LoadGroups"], ex); }
    }

    [RelayCommand]
    private void CreateGroup()
    {
        if (string.IsNullOrWhiteSpace(NewGroupName))
        {
            StatusMessage = LocalizationManager.Instance["GroupMgr_EnterName"];
            return;
        }

        try { _groupService.Create(NewGroupName.Trim()); }
        catch (Exception ex) { StatusMessage = ex.Message; LogService.Error(LocalizationManager.Instance["Op_CreateGroup"], ex); return; }
        NewGroupName = string.Empty;
        LoadGroups();
        StatusMessage = LocalizationManager.Instance["GroupMgr_Created"];
    }

    [RelayCommand]
    private void RenameGroup()
    {
        if (SelectedGroup == null)
        {
            StatusMessage = LocalizationManager.Instance["GroupMgr_SelectToRename"];
            return;
        }

        if (string.IsNullOrWhiteSpace(NewGroupName))
        {
            StatusMessage = LocalizationManager.Instance["GroupMgr_EnterNewName"];
            return;
        }

        try { _groupService.Rename(SelectedGroup.Id, NewGroupName.Trim()); }
        catch (Exception ex) { StatusMessage = ex.Message; LogService.Error(LocalizationManager.Instance["Op_RenameGroup"], ex); return; }
        NewGroupName = string.Empty;
        LoadGroups();
        StatusMessage = LocalizationManager.Instance["GroupMgr_Renamed"];
    }

    [RelayCommand]
    private void DeleteGroup()
    {
        if (SelectedGroup == null)
        {
            StatusMessage = LocalizationManager.Instance["GroupMgr_SelectToDelete"];
            return;
        }

        try { _groupService.Delete(SelectedGroup.Id); }
        catch (Exception ex) { StatusMessage = ex.Message; LogService.Error(LocalizationManager.Instance["Op_DeleteGroup"], ex); return; }
        SelectedGroup = null;
        LoadGroups();
        StatusMessage = LocalizationManager.Instance["GroupMgr_Deleted"];
    }
}
