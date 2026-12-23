using CommunityToolkit.Mvvm.Input;
using ExpenseTracker.CurrencyConverter;
using ExpenseTracker.Data;
using ExpenseTracker.Tools;
using ExpenseTracker.Wpf;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;

using Clipboard = System.Windows.Clipboard;
using MessageBox = System.Windows.MessageBox;

namespace ExpenseTracker.View.Templates
{
    public class ExpenseViewModel : ViewModel
    {
        private VariableExpense _Expense;
        public VariableExpense Expense
        {
            get => _Expense;
            set
            {
                SetProperty(ref _Expense, value);
                // Set the Main Currency
                AppInstance.Connection.MainCurrency = Expense.DataCurrency;
            }
        }

        public string MainCurrencyString
        {
            get
            {
                return Expense != null ? Expense.CurrencySymbol : string.Empty;
            }
        }

        private List<DataEntry> _selectedDataEntries = new();
        public List<DataEntry> SelectedDataEntries
        {
            get => _selectedDataEntries;
            set => SetProperty(ref _selectedDataEntries, value);
        }

        // Used in the Control DataTemplate
        public List<string> Categories => DataManager.Instance.DataCategories.ExpenseCategories;
        public List<string> PaymentChannels => DataManager.Instance.DataCategories.PaymentChannels;
        public IReadOnlyList<CurrencyInfo> CurrencyInfos => CurrencyInfo.AllCurrencies;
        #region Commands
        public ICommand RemoveEntryCommand { get; }
        public ICommand CopyEntryCommand { get; }
        public ICommand PasteEntryCommand { get; }
        public ICommand SortEntriesCommand { get; }
        #endregion

        public ExpenseViewModel()
        {
            RemoveEntryCommand = new RelayCommand(RemoveEntry);
            CopyEntryCommand = new RelayCommand(CopyEntriesToClipboard);
            PasteEntryCommand = new RelayCommand(ProcessEntriesFromClipboard);
            SortEntriesCommand = new RelayCommand(SortEntriesByDescription);
        }

        public override string ToString()
        {
            return Expense != null ? Expense.Name : "!Error";
        }

        public override bool Equals(object obj)
        {
            if (obj is ExpenseViewModel _other)
            {
                return Guid.Equals(Expense.UniqueGuid, _other.Expense.UniqueGuid);
            }
            return false;
        }
        public override int GetHashCode()
        {
            return HashCode.Combine(base.GetHashCode()
                , Expense.UniqueGuid.GetHashCode());
        }
        public void CopyEntriesToClipboard()
        {
            if (SelectedDataEntries.Count == 0)
            {
                return;
            }

            string clipboard = JsonUtils.SerializeArrayToString(SelectedDataEntries);
            Clipboard.SetText(clipboard);
        }

        public void ProcessEntriesFromClipboard()
        {
            string clipboard = Clipboard.GetText();
            List<DataEntry> _deserializedEntries = JsonUtils.DeserializeArrayFromString<List<DataEntry>>(clipboard);
            if (_deserializedEntries == null)
            {
                return;
            }

            foreach (DataEntry entry in _deserializedEntries)
            {
                // A pasted entry is a new entry, even when it came from this expense.
                entry.Id = Guid.NewGuid();
                Expense.Entries.Add(entry);
            }
        }
        private void RemoveEntry()
        {
            DialogResult dialogResult = (DialogResult)MessageBox.Show("Are your sure you want to remove the entry?"
               , "Remove Entry"
               , MessageBoxButton.YesNo
               , MessageBoxImage.Question);

            if (dialogResult != DialogResult.Yes)
            {
                return;
            }

            if (SelectedDataEntries != null)
            {
                // DataEntry.Equals compares IDs, so ObservableCollection.Remove can remove
                // a different instance when legacy/imported data contains duplicate IDs.
                foreach (DataEntry entry in SelectedDataEntries.ToList())
                {
                    int index = Expense.Entries
                        .Select((candidate, candidateIndex) => new { candidate, candidateIndex })
                        .Where(item => ReferenceEquals(item.candidate, entry))
                        .Select(item => item.candidateIndex)
                        .DefaultIfEmpty(-1)
                        .First();

                    if (index >= 0)
                    {
                        Expense.Entries.RemoveAt(index);
                    }
                }
                SelectedDataEntries.Clear();
            }
        }
        private void SortEntriesByDescription()
        {
            if (Expense.Entries == null)
            {
                return;
            }

            var sortedList = Expense.Entries
                .OrderBy(f => f.Description)
                .ToList();

            for (int i = 0; i < sortedList.Count; ++i)
            {
                int currentIndex = Expense.Entries.IndexOf(sortedList[i]);
                if (currentIndex != i)
                {
                    Expense.Entries.Move(currentIndex, i);
                }
            }
        }

        public void GenerateExpenseDataReport()
        {
            ExpenseDataReport newExpenseReport = new() { DataCurrency = Expense.DataCurrency };

            foreach (DataEntry entry in Expense.Entries)
            {
                newExpenseReport.TotalAmount += entry.Amount;
                newExpenseReport.AddCategoryReport(entry);
            }

            newExpenseReport.TotalAmount = (float)Math.Round(newExpenseReport.TotalAmount, 2);
            newExpenseReport.UnPaidAmount = newExpenseReport.TotalAmount;
            newExpenseReport.Savings = (float)Math.Round(Expense.Budget - newExpenseReport.TotalAmount, 2);

            Expense.Report = newExpenseReport;
        }
    }
}
