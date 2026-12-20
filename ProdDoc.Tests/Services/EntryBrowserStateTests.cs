using ProdDoc.Web.Services.Entries;

namespace ProdDoc.Tests.Services;

/// <summary>Pamięć filtrów listy wpisów: licznik aktywnych filtrów, czyszczenie, przekazanie do zapytania.</summary>
public class EntryBrowserStateTests
{
    [Fact]
    public void NewState_HasNoFilters_AndFirstPage()
    {
        var state = new EntryBrowserState();

        Assert.Equal(0, state.ActiveFilterCount);
        Assert.Equal(1, state.Page);
        Assert.True(state.ToFilter().IsEmpty);
    }

    [Fact]
    public void ActiveFilterCount_CountsEachSetFilter_AndIgnoresBlankKeys()
    {
        var state = new EntryBrowserState
        {
            InjectorKey = "3",
            MoldKey = "   ",              // same spacje = brak filtra
            From = new DateTime(2026, 12, 1),
            To = null
        };

        Assert.Equal(2, state.ActiveFilterCount);
    }

    // Zarówno "z robotem" (true), jak i "bez robota" (false) to ustawiony filtr. Tylko null znaczy "wszystkie".
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ActiveFilterCount_CountsRobotFilter_ForBothAnswers(bool choice)
    {
        var state = new EntryBrowserState { WorksWithRobot = choice };

        Assert.Equal(1, state.ActiveFilterCount);
        Assert.False(state.ToFilter().IsEmpty);
    }

    [Fact]
    public void ToFilter_CopiesAllValues()
    {
        var from = new DateTime(2026, 12, 1);
        var to = new DateTime(2026, 12, 20);
        var state = new EntryBrowserState
        {
            InjectorKey = "3", MoldKey = "100403", From = from, To = to, WorksWithRobot = false
        };

        var filter = state.ToFilter();

        Assert.Equal("3", filter.InjectorKey);
        Assert.Equal("100403", filter.MoldKey);
        Assert.Equal(from, filter.From);
        Assert.Equal(to, filter.To);
        Assert.False(filter.WorksWithRobot);
        Assert.False(filter.IsEmpty);
    }

    [Fact]
    public void ClearFilters_ResetsFiltersAndPage_ButKeepsPanelState()
    {
        var state = new EntryBrowserState
        {
            InjectorKey = "3", MoldKey = "100403",
            From = new DateTime(2026, 12, 1), To = new DateTime(2026, 12, 20),
            WorksWithRobot = true,
            Page = 4, FiltersOpen = true
        };

        state.ClearFilters();

        Assert.Equal(0, state.ActiveFilterCount);
        Assert.Null(state.WorksWithRobot);
        Assert.Equal(1, state.Page);
        Assert.True(state.FiltersOpen);    // panel filtrów zostaje otwarty, użytkownik dalej z niego korzysta
    }
}
