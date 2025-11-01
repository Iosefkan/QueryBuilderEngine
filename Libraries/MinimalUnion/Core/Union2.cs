namespace MinimalUnion;

public readonly struct Union<T1, T2, T3> : IUnion
{
    private readonly T1 _value1;
    private readonly T2 _value2;
    private readonly T3 _value3;
    private readonly int _index;

    private Union(int index, T1 value1 = default!, T2 value2 = default!, T3 value3 = default!)
    {
        _index = index;
        _value1 = value1;
        _value2 = value2;
        _value3 = value3;
    }
    
    public static implicit operator Union<T1, T2, T3>(T1 value) => new Union<T1, T2, T3>(0, value1: value);
    public static implicit operator Union<T1, T2, T3>(T2 value) => new Union<T1, T2, T3>(1, value2: value);
    public static implicit operator Union<T1, T2, T3>(T3 value) => new Union<T1, T2, T3>(2, value3: value);
    public int Index => _index;

    public object Value => _index switch
    {
        0 => _value1!,
        1 => _value2!,
        2 => _value3!,
        _ => throw new InvalidOperationException()
    };

    public void Map(Action<T1> action1, Action<T2> action2, Action<T3> action3)
    {
        switch (_index)
        {
            case 0:
                action1(_value1);
                break;
            case 1:
                action2(_value2);
                break;
            case 2:
                action3(_value3);
                break;
            default:
                throw new InvalidOperationException();
        }
    }

    public T Map<T>(Func<T1, T> action1, Func<T2, T> action2, Func<T3, T> action3)
    {
        switch (_index)
        {
            case 0: return action1(_value1);
            case 1: return action2(_value2);
            case 2: return action3(_value3);
            default:
                throw new InvalidOperationException();
        }
    }

    public Task<T> Map<T>(Func<T1, Task<T>> action1, Func<T2, Task<T>> action2, Func<T3, Task<T>> action3)
    {
        switch (_index)
        {
            case 0: return action1(_value1);
            case 1: return action2(_value2);
            case 2: return action3(_value3);
            default:
                throw new InvalidOperationException();
        }
    }
    
    public bool TryGetT1(out T1 value)
    {
        if (_index != 0)
        {
            value = default!;
            return false;
        }
        
        value = _value1!;
        return true;
    }
    
    public bool TryGetT2(out T2 value)
    {
        if (_index != 1)
        {
            value = default!;
            return false;
        }
        
        value = _value2!;
        return true;
    }

    public bool TryGetT3(out T3 value)
    {
        if (_index != 2)
        {
            value = default!;
            return false;
        }
        
        value = _value3!;
        return true;
    }
    
    public Union<TNew, T2, T3> MapT1<TNew>(Func<T1, TNew> action)
    {
        return _index switch
        {
            0 => action(_value1),
            1 => _value2,
            2 => _value3,
            _ => throw new InvalidOperationException()
        };
    }
    
    public async Task<Union<TNew, T2, T3>> MapT1<TNew>(Func<T1, Task<TNew>> action)
    {
        return _index switch
        {
            0 => await action(_value1),
            1 => _value2,
            2 => _value3,
            _ => throw new InvalidOperationException()
        };
    }

    public Union<T1, TNew, T3> MapT2<TNew>(Func<T2, TNew> action)
    {
        return _index switch
        {
            0 => _value1,
            1 => action(_value2),
            2 => _value3,
            _ => throw new InvalidOperationException()
        };
    }
    
    public async Task<Union<T1, TNew, T3>> MapT2<TNew>(Func<T2, Task<TNew>> action)
    {
        return _index switch
        {
            0 => _value1,
            1 => await action(_value2),
            2 => _value3,
            _ => throw new InvalidOperationException()
        };
    }
    
    public Union<T1, T2, TNew> MapT3<TNew>(Func<T3, TNew> action)
    {
        return _index switch
        {
            0 => _value1,
            1 => _value2,
            2 => action(_value3),
            _ => throw new InvalidOperationException()
        };
    }
    
    public async Task<Union<T1, T2, TNew>> MapT3<TNew>(Func<T3, Task<TNew>> action)
    {
        return _index switch
        {
            0 => _value1,
            1 => _value2,
            2 => await action(_value3),
            _ => throw new InvalidOperationException()
        };
    }
}