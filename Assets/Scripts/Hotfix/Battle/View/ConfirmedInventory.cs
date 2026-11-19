using System.IO;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Items;

/// <summary>单个角色在一帧确认状态中的栏位定义和道具动作。</summary>
public readonly struct ConfirmedInventory
{
    public readonly (long Id, ItemConfig Item, WeaponItemModuleConfig Module) Weapon;
    public readonly (ItemConfig Item, SupplyKind Kind) Supply;
    public readonly (ItemConfig Item, ThrowableKind Kind) Throwable;
    public readonly ItemUseState Use;
    public readonly ItemThrowState Throw;

    private ConfirmedInventory((long, ItemConfig, WeaponItemModuleConfig) weapon, (ItemConfig, SupplyKind) supply,
        (ItemConfig, ThrowableKind) throwable, ItemUseState use, ItemThrowState throwing)
    {
        Weapon = weapon;
        Supply = supply;
        Throwable = throwable;
        Use = use;
        Throw = throwing;
    }

    public static ConfirmedInventory Read(byte[] data, ItemLibrary library)
    {
        using var stream = new MemoryStream(data, false);
        using var reader = new BinaryReader(stream);
        var items = InventoryComp.ReadItems(reader, library, out _, out _, out _, out ItemUseState use, out ItemThrowState throwing);
        try
        {
            if (stream.Position != stream.Length)
                throw new InvalidDataException("确认物品容器快照长度不匹配。");
            (long, ItemConfig, WeaponItemModuleConfig) weapon = default;
            (ItemConfig, SupplyKind) supply = default;
            (ItemConfig, ThrowableKind) throwable = default;
            foreach (IItem item in items.Values)
            {
                switch (InventoryComp.GetSlot(item))
                {
                    case ItemSlot.Weapon:
                        weapon = (item.Id, item.Config, item.GetModule<WeaponItemModule>().Config);
                        break;
                    case ItemSlot.Supply:
                        supply = (item.Config, item.GetModule<SupplyItemModule>().Config.Kind);
                        break;
                    case ItemSlot.Throwable:
                        throwable = (item.Config, item.GetModule<ThrowableItemModule>().Config.Kind);
                        break;
                }
            }
            return new ConfirmedInventory(weapon, supply, throwable, use, throwing);
        }
        finally
        {
            foreach (IItem item in items.Values) item.Dispose();
        }
    }
}
