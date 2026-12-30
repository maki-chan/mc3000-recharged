using System.Collections.ObjectModel;

namespace Mc3000Recharged.App.Extensions;

internal static class ObservableCollectionExtensions
{
    extension<T>(ObservableCollection<T> collection)
    {
        #region Internal Methods

        /// <summary>
        /// Gives the collection the same items in the same order, but only touches those that have changed, so that a list keeps its
        /// position and its selection. Returns false if nothing has changed.
        /// </summary>
        internal bool Synchronize(IReadOnlyList<T> items)
        {
            if (collection.SequenceEqual(items))
            {
                return false;
            }

            foreach (var item in collection.Except(items).ToArray())
            {
                collection.Remove(item);
            }

            for (var index = 0; index < items.Count; index++)
            {
                var current = collection.IndexOf(items[index]);

                if (current < 0)
                {
                    collection.Insert(index, items[index]);
                }
                else if (current != index)
                {
                    collection.Move(current, index);
                }
            }

            return true;
        }

        #endregion
    }
}
