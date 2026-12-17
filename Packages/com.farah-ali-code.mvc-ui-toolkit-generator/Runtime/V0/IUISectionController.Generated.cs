namespace UxmlMvcGeneratorNs.V0
{
    public interface IUISectionController
    {
        //TODO ADD load and save func and applydatatoview (load/applydatatoview will be hard coded anns save will persist the whole dataClass)
        void Save(bool SaveChildren=true);

        void Load(bool LoadChildren =true);

        void UpdateUi(bool UpdateChildren=true);

        void Show();

        void Hide();

    }
}
